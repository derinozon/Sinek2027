using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Rendering.Universal;
using Frauma.Core;
using Frauma.Lux;
using Frauma.Sinek;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using HDDecal = UnityEngine.Rendering.HighDefinition.DecalProjector;
using HDFog = UnityEngine.Rendering.HighDefinition.Fog;
using HDExposure = UnityEngine.Rendering.HighDefinition.Exposure;

var log = new StringBuilder();
var ci = CultureInfo.InvariantCulture;
const string SP = "C:/Users/Derin/AppData/Local/Temp/claude/69f6323a33aba32e/24ef6d22-286c-43f6-bdd4-1569ebee8e59/scratchpad/";

// ---------- constants ----------
Camera mainCam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).First(c => c.name == "Main Camera");
var globalProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Frauma.Sinek/Scenes/DEMO/DemoGlobalVolume.asset");
globalProfile.TryGet<HDExposure>(out var exposureOverride);
if (exposureOverride.mode.value != UnityEngine.Rendering.HighDefinition.ExposureMode.UsePhysicalCamera) return "ABORT: exposure mode changed";
float K = ColorUtils.ConvertEV100ToExposure(ColorUtils.ComputeEV100(mainCam.aperture, mainCam.shutterSpeed, mainCam.iso) - exposureOverride.compensation.value);
var exhibitProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Frauma.Sinek/Settings/GraphicsSettings/ExhibitVolume.asset");
exhibitProfile.TryGet<HDFog>(out var fog);
Color albedo = fog.albedo.value;
float fogK = (albedo.r + albedo.g + albedo.b) / 3f / fog.meanFreePath.value;
log.AppendLine($"K={K:R} fogK={fogK:R}");

int Tier(int level, bool useOverride, int ov) {
	if (useOverride) return ov <= 512 ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow : ov <= 1024 ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
	return level <= 0 ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow : level == 1 ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
}

// Light conversion data, from the HDRP light settings.
(float intensity, bool enabled, LightmapBakeType bake, bool needsFake, float density, bool fakeShadows, int tier, string kind) Target(LightType type, float hdI, LightmapBakeType bake, bool enabled, LightShadows shadows, bool diff, bool spec, float dimmer, bool affVol, float volDimmer, int level, bool useOv, int ov) {
	bool punctual = type == LightType.Spot || type == LightType.Point || type == LightType.Directional;
	bool fogOnly = (!diff && !spec) || (bake != LightmapBakeType.Baked && dimmer == 0f);
	float urp = hdI * K / (punctual ? Mathf.PI : 1f);
	if (bake != LightmapBakeType.Baked && !fogOnly) urp *= dimmer;
	bool specOnly = !diff && spec;
	bool needsFake = enabled && (type == LightType.Spot || type == LightType.Point) && bake != LightmapBakeType.Baked && affVol && volDimmer > 0f;
	bool area = type == LightType.Rectangle || type == LightType.Disc;
	var newBake = area && bake != LightmapBakeType.Baked ? LightmapBakeType.Baked : bake;
	bool newEnabled = enabled && !fogOnly && !specOnly;
	string kind = fogOnly ? "fogOnly" : specOnly ? "specOnly" : area && bake != LightmapBakeType.Baked ? "area->baked" : "normal";
	return (urp, newEnabled, newBake, needsFake, fogK * volDimmer, type == LightType.Spot && shadows != LightShadows.None, Tier(level, useOv, ov), kind);
}

void ConfigureFake(FakeVolumetric f, float density, bool shadows) {
	f.density = density;
	f.shadows = shadows;
	f.samples = shadows ? FakeVolumetricSamples.Sixteen : FakeVolumetricSamples.Eight;
	f.Bake();
}

void EnsureUrpLight(Light l, int tier) {
	if (!l.TryGetComponent(out UniversalAdditionalLightData u))
		u = l.gameObject.AddComponent<UniversalAdditionalLightData>();
	var so = new SerializedObject(u);
	so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = tier;
	so.ApplyModifiedPropertiesWithoutUndo();
}

void ConvertDecal(GameObject go, HDDecal hd) {
	var size = hd.size; var pivot = hd.pivot; var uvScale = hd.uvScale; var uvBias = hd.uvBias; var fade = hd.fadeFactor;
	var draw = hd.drawDistance; var fadeScale = hd.fadeScale; var a0 = hd.startAngleFade; var a1 = hd.endAngleFade;
	var mat = hd.material; var scaleMode = hd.scaleMode; bool en = hd.enabled;
	Object.DestroyImmediate(hd, true);
	var u = go.AddComponent<UnityEngine.Rendering.Universal.DecalProjector>();
	u.material = mat; u.size = size; u.pivot = pivot; u.uvScale = uvScale; u.uvBias = uvBias; u.fadeFactor = fade;
	u.drawDistance = draw; u.fadeScale = fadeScale; u.startAngleFade = a0; u.endAngleFade = a1;
	u.scaleMode = scaleMode == UnityEngine.Rendering.HighDefinition.DecalScaleMode.InheritFromHierarchy ? UnityEngine.Rendering.Universal.DecalScaleMode.InheritFromHierarchy : UnityEngine.Rendering.Universal.DecalScaleMode.ScaleInvariant;
	u.enabled = en;
}

// ---------- record scene state that prefab conversion would overwrite ----------
var flickers = new Dictionary<string, float>();
foreach (var f in Object.FindObjectsByType<LightFlicker>(FindObjectsInactive.Include))
	flickers[GlobalObjectId.GetGlobalObjectIdSlow(f).ToString()] = f.dimmingAmount;
var userFakes = new Dictionary<string, (bool en, float density, FakeVolumetricSamples samples, bool shadows, Texture2D cookie)>();
foreach (var f in Object.FindObjectsByType<FakeVolumetric>(FindObjectsInactive.Include))
	userFakes[GlobalObjectId.GetGlobalObjectIdSlow(f.GetComponent<Light>()).ToString()] = (f.enabled, f.density, f.samples, f.shadows, f.cookie);
var instanceDecals = new Dictionary<string, (Vector3 size, Vector3 pivot, Vector2 uvScale, Vector2 uvBias, float fade, float draw, float fadeScale, float a0, float a1, Material mat, bool en)>();
foreach (var d in Object.FindObjectsByType<HDDecal>(FindObjectsInactive.Include))
	if (PrefabUtility.IsPartOfPrefabInstance(d))
		instanceDecals[GlobalObjectId.GetGlobalObjectIdSlow(d.gameObject).ToString()] = (d.size, d.pivot, d.uvScale, d.uvBias, d.fadeFactor, d.drawDistance, d.fadeScale, d.startAngleFade, d.endAngleFade, d.material, d.enabled);

// ---------- prefab assets ----------
string[] prefabs = {
	"Assets/Frauma.Sinek/Prefabs/Spot Light.prefab", "Assets/Frauma.Sinek/Prefabs/DEMO/Bullet.prefab", "Assets/Frauma.Sinek/Prefabs/DEMO/TV.prefab",
	"Assets/Frauma.Sinek/Prefabs/DEMO/Turret.prefab", "Assets/Frauma.Sinek/Prefabs/DEMO/RoboCleaner.prefab", "Assets/Frauma.Sinek/Prefabs/DEMO/SectorCamera.prefab",
	"Assets/Frauma.Sinek/Prefabs/FlyBlob.prefab", "Assets/Frauma.Sinek/Prefabs/UI/UI.prefab" };
foreach (var path in prefabs) {
	var root = PrefabUtility.LoadPrefabContents(path);
	foreach (var l in root.GetComponentsInChildren<Light>(true)) {
		if (PrefabUtility.GetCorrespondingObjectFromSource(l) != null) { log.AppendLine($"  SKIP nested light {l.name} in {path}"); continue; }
		var hd = l.GetComponent<HDAdditionalLightData>();
		if (hd == null) continue;
		var t = Target(l.type, l.intensity, l.lightmapBakeType, l.enabled, l.shadows, hd.affectDiffuse, hd.affectSpecular, hd.lightDimmer, hd.affectsVolumetric, hd.volumetricDimmer, hd.shadowResolution.level, hd.shadowResolution.useOverride, hd.shadowResolution.@override);
		Object.DestroyImmediate(hd, true);
		EnsureUrpLight(l, t.tier);
		l.intensity = t.intensity; l.lightmapBakeType = t.bake; l.enabled = t.enabled;
		if (t.needsFake) {
			if (!l.TryGetComponent(out FakeVolumetric f))
				f = l.gameObject.AddComponent<FakeVolumetric>();
			ConfigureFake(f, t.density, t.fakeShadows);
		}
		log.AppendLine($"  prefab light {path.Substring(path.LastIndexOf('/') + 1)}:{l.name} {t.kind} I={t.intensity:F4} en={t.enabled} fake={(t.needsFake ? t.density.ToString("F4") : "-")}");
	}
	foreach (var f in root.GetComponentsInChildren<LightFlicker>(true)) {
		if (PrefabUtility.GetCorrespondingObjectFromSource(f) != null) continue;
		f.dimmingAmount *= fogK;
		log.AppendLine($"  prefab flicker {f.name} -> {f.dimmingAmount:F5}");
	}
	foreach (var d in root.GetComponentsInChildren<HDDecal>(true)) {
		if (PrefabUtility.GetCorrespondingObjectFromSource(d) != null) { log.AppendLine($"  SKIP nested decal {d.name}"); continue; }
		string decalName = d.name;
		ConvertDecal(d.gameObject, d);
		log.AppendLine($"  prefab decal {decalName}");
	}
	foreach (var v in root.GetComponentsInChildren<CustomPassVolume>(true)) {
		float blur = 3.5f;
		foreach (var p in v.customPasses)
			if (p is FullScreenCustomPass fs && fs.fullscreenPassMaterial != null && fs.fullscreenPassMaterial.HasProperty("_UI_Blur"))
				blur = fs.fullscreenPassMaterial.GetFloat("_UI_Blur");
		var go = v.gameObject;
		Object.DestroyImmediate(v, true);
		var pass = go.AddComponent<UIBlurPass>();
		pass.shader = Shader.Find("Hidden/Frauma/UIBlurPass");
		pass.blur = blur;
		log.AppendLine($"  prefab UI blur on {go.name} blur={blur} shader={(pass.shader != null)}");
	}
	PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
	PrefabUtility.UnloadPrefabContents(root);
	log.AppendLine($"saved {path} ok={ok}");
}

// ---------- scene lights ----------
foreach (var line in System.IO.File.ReadAllLines(SP + "lights.tsv")) {
	var c = line.Split('\t');
	if (c[0] == "NOHD") continue;
	GlobalObjectId.TryParse(c[0], out var gid);
	var l = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as Light;
	if (l == null) { log.AppendLine("  MISSING light " + c[1]); continue; }
	var type = (LightType)System.Enum.Parse(typeof(LightType), c[2]);
	var bake = (LightmapBakeType)System.Enum.Parse(typeof(LightmapBakeType), c[4]);
	var shadows = (LightShadows)System.Enum.Parse(typeof(LightShadows), c[6]);
	var t = Target(type, float.Parse(c[3], ci), bake, c[5] == "1", shadows, c[7] == "1", c[8] == "1", float.Parse(c[9], ci), c[10] == "1", float.Parse(c[11], ci), int.Parse(c[12]), c[13] == "1", int.Parse(c[14]));
	var hd = l.GetComponent<HDAdditionalLightData>();
	if (hd != null) Object.DestroyImmediate(hd);
	EnsureUrpLight(l, t.tier);
	l.intensity = t.intensity; l.lightmapBakeType = t.bake; l.enabled = t.enabled;

	var fakes = l.GetComponents<FakeVolumetric>();
	string key = c[0];
	bool hasUser = userFakes.TryGetValue(key, out var user);
	FakeVolumetric keep = null;
	if (fakes.Length > 1) {
		keep = fakes.First(f => !PrefabUtility.IsAddedComponentOverride(f));
		foreach (var f in fakes) if (f != keep) Object.DestroyImmediate(f);
	}
	else if (fakes.Length == 1) keep = fakes[0];
	if (hasUser) {
		if (keep == null) keep = l.gameObject.AddComponent<FakeVolumetric>();
		keep.enabled = user.en; keep.density = user.density; keep.samples = user.samples; keep.shadows = user.shadows; keep.cookie = user.cookie; keep.Bake();
	}
	else if (t.needsFake) {
		if (keep == null) keep = l.gameObject.AddComponent<FakeVolumetric>();
		keep.enabled = true;
		ConfigureFake(keep, t.density, t.fakeShadows);
	}
	else if (keep != null) keep.enabled = false;
	log.AppendLine($"  light {c[1]} {t.kind} I={t.intensity:F4} en={t.enabled} bake={t.bake} fake={(hasUser ? "user" : t.needsFake ? t.density.ToString("F4") : keep != null ? "disabled" : "-")}");
}

foreach (var kv in flickers) {
	GlobalObjectId.TryParse(kv.Key, out var gid);
	var f = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as LightFlicker;
	if (f == null) { log.AppendLine("  MISSING flicker"); continue; }
	f.dimmingAmount = kv.Value * fogK;
	EditorUtility.SetDirty(f);
}

// ---------- scene decals ----------
int decals = 0;
foreach (var d in Object.FindObjectsByType<HDDecal>(FindObjectsInactive.Include)) { ConvertDecal(d.gameObject, d); decals++; }
foreach (var kv in instanceDecals) {
	GlobalObjectId.TryParse(kv.Key, out var gid);
	var go = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as GameObject;
	var u = go != null ? go.GetComponent<UnityEngine.Rendering.Universal.DecalProjector>() : null;
	if (u == null) { log.AppendLine("  MISSING instance decal"); continue; }
	var v = kv.Value;
	u.size = v.size; u.pivot = v.pivot; u.uvScale = v.uvScale; u.uvBias = v.uvBias; u.fadeFactor = v.fade; u.drawDistance = v.draw; u.fadeScale = v.fadeScale; u.startAngleFade = v.a0; u.endAngleFade = v.a1; u.material = v.mat; u.enabled = v.en;
}
log.AppendLine($"scene decals converted={decals} instance decals reapplied={instanceDecals.Count}");

// ---------- cameras ----------
foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include)) {
	var hd = cam.GetComponent<HDAdditionalCameraData>();
	if (hd == null) continue;
	var aa = hd.antialiasing; var taa = hd.TAAQuality; bool dither = hd.dithering; bool nan = hd.stopNaNs; var layers = hd.volumeLayerMask;
	var clear = hd.clearColorMode; var bg = hd.backgroundColorHDR;
	var dyn = cam.GetComponent<HDDynamicResolution>();
	if (dyn != null) Object.DestroyImmediate(dyn);
	Object.DestroyImmediate(hd);
	var u = cam.GetUniversalAdditionalCameraData();
	u.renderPostProcessing = true;
	u.antialiasing = aa == HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing ? AntialiasingMode.TemporalAntiAliasing
		: aa == HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing ? AntialiasingMode.FastApproximateAntialiasing
		: aa == HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
	u.taaSettings.quality = taa == HDAdditionalCameraData.TAAQualityLevel.Low ? TemporalAAQuality.Low : taa == HDAdditionalCameraData.TAAQualityLevel.Medium ? TemporalAAQuality.Medium : TemporalAAQuality.High;
	u.dithering = dither; u.stopNaN = nan; u.volumeLayerMask = layers;
	cam.clearFlags = CameraClearFlags.SolidColor;
	cam.backgroundColor = clear == HDAdditionalCameraData.ClearColorMode.Color ? bg : Color.black;
	EditorUtility.SetDirty(u);
	log.AppendLine($"  camera {cam.name} aa={u.antialiasing} taa={u.taaSettings.quality}");
}

// ---------- reflection probes ----------
foreach (var rp in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include)) {
	var hd = rp.GetComponent<HDAdditionalReflectionData>();
	if (hd == null) continue;
	var inf = hd.settingsRaw.influence;
	float blend = Mathf.Max(Mathf.Max(inf.boxBlendDistancePositive.x, inf.boxBlendDistancePositive.y, inf.boxBlendDistancePositive.z), Mathf.Max(inf.boxBlendDistanceNegative.x, inf.boxBlendDistanceNegative.y, inf.boxBlendDistanceNegative.z));
	float mult = hd.settingsRaw.lighting.multiplier;
	Object.DestroyImmediate(hd);
	rp.mode = ReflectionProbeMode.Baked;
	rp.boxProjection = true;
	rp.blendDistance = blend;
	rp.intensity = mult;
	log.AppendLine($"  probe {rp.name} blend={blend} intensity={mult}");
}

// ---------- ground fog ----------
Color meanLightmap = new Color(2.1683f, 1.7683f, 1.7325f);
foreach (var lvf in Object.FindObjectsByType<LocalVolumetricFog>(FindObjectsInactive.Include)) {
	var p = lvf.parameters; var go = lvf.gameObject;
	if (go.transform.childCount != 0 || go.transform.localScale != Vector3.one) { log.AppendLine("  ABORT fog: has children or scale"); continue; }
	Object.DestroyImmediate(lvf);
	go.transform.localScale = p.size;
	var ff = go.AddComponent<FakeFog>();
	var linear = new Color(p.albedo.r * meanLightmap.r * K, p.albedo.g * meanLightmap.g * K, p.albedo.b * meanLightmap.b * K);
	ff.color = linear.gamma;
	ff.density = Mathf.Min(1f, 1f / p.meanFreePath);
	log.AppendLine($"  fog {go.name} scale={p.size} color(linear)={linear} density={ff.density}");
}

// ---------- environment ----------
foreach (var s in Object.FindObjectsByType<StaticLightingSky>(FindObjectsInactive.Include)) Object.DestroyImmediate(s);
float ambient = 0.561f * 1.144f * K;
RenderSettings.skybox = null;
RenderSettings.ambientMode = AmbientMode.Flat;
RenderSettings.ambientLight = new Color(ambient, ambient, ambient).gamma;
RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
RenderSettings.customReflectionTexture = null;
RenderSettings.fog = true;
RenderSettings.fogMode = FogMode.Exponential;
RenderSettings.fogDensity = 1f / fog.meanFreePath.value;
RenderSettings.fogColor = Color.black;
log.AppendLine($"ambient linear={ambient:F5} fogDensity={RenderSettings.fogDensity:F5}");

// ---------- leftover HDRP components ----------
var hdAsm = typeof(HDAdditionalLightData).Assembly;
var left = Object.FindObjectsByType<Component>(FindObjectsInactive.Include).Where(c => c != null && c.GetType().Assembly == hdAsm).Select(c => c.GetType().Name + "@" + c.name).ToList();
log.AppendLine("HDRP components left in scene: " + left.Count + " " + string.Join(", ", left.Take(20)));

var scene = EditorSceneManager.GetActiveScene();
EditorSceneManager.MarkSceneDirty(scene);
log.AppendLine("scene saved=" + EditorSceneManager.SaveScene(scene));
System.IO.File.WriteAllText(SP + "s2_log.txt", log.ToString());
return log.ToString();
