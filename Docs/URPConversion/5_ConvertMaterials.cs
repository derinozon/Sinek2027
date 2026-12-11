using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

var log = new StringBuilder();
const string SP = "C:/Users/Derin/AppData/Local/Temp/claude/69f6323a33aba32e/24ef6d22-286c-43f6-bdd4-1569ebee8e59/scratchpad/";
const float K = 0.13333334f;

Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).FirstOrDefault(t => t != null);
ShaderGUI Gui(string fullName) => (ShaderGUI)Activator.CreateInstance(FindType(fullName), true);
var litGui = Gui("UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
var unlitGui = Gui("UnityEditor.Rendering.Universal.ShaderGUI.UnlitShader");
var sgLitGui = Gui("UnityEditor.ShaderGraphLitGUI");
var sgUnlitGui = Gui("UnityEditor.ShaderGraphUnlitGUI");

var urpLit = Shader.Find("Universal Render Pipeline/Lit");
var urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
var decalShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Frauma.Sinek/Shaders/FraumaDecal.shadergraph");
if (!urpLit || !urpUnlit || !decalShader) return "ABORT missing target shader";

float HdBlendToUrp(float b) => b == 1f ? 2f : b == 4f ? 1f : 0f;

void SetSurface(Material m, float surface, float blend, bool clip, float cutoff, bool doubleSided, float sortPriority) {
	if (m.HasProperty("_Surface")) m.SetFloat("_Surface", surface);
	if (m.HasProperty("_Blend")) m.SetFloat("_Blend", blend);
	if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", clip ? 1f : 0f);
	if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutoff);
	if (m.HasProperty("_Cull")) m.SetFloat("_Cull", doubleSided ? 0f : 2f);
	if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", Mathf.Clamp(sortPriority, -50f, 50f));
	if (m.HasProperty("_ReceiveShadows")) m.SetFloat("_ReceiveShadows", 1f);
	if (m.HasProperty("_CastShadows")) m.SetFloat("_CastShadows", 1f);
}

MaterialGlobalIlluminationFlags EmissionFlags(MaterialGlobalIlluminationFlags flags, bool emits) =>
	emits && flags == MaterialGlobalIlluminationFlags.EmissiveIsBlack ? MaterialGlobalIlluminationFlags.None : flags;

// ---------- mask remap baking ----------
var remapShader = ShaderUtil.CreateShaderAsset(@"Shader ""Hidden/FraumaMaskRemap"" {
Properties { _MainTex("""", 2D) = ""white"" {} }
SubShader { Pass { ZTest Always Cull Off ZWrite Off
CGPROGRAM
#pragma vertex vert_img
#pragma fragment frag
#include ""UnityCG.cginc""
sampler2D _MainTex; float4 _Metal; float4 _Smooth;
float4 frag(v2f_img i) : SV_Target { float4 c = tex2D(_MainTex, i.uv); c.r = lerp(_Metal.x, _Metal.y, c.r); c.a = lerp(_Smooth.x, _Smooth.y, c.a); return c; }
ENDCG } } }", false);
var remapMat = new Material(remapShader);

Texture2D BakeMask(Material m, Texture mask, float mMin, float mMax, float sMin, float sMax) {
	string maskPath = AssetDatabase.GetAssetPath(mask);
	string outPath = Path.GetDirectoryName(AssetDatabase.GetAssetPath(m)).Replace('\\', '/') + "/" + m.name + "_URPMask.png";
	remapMat.SetVector("_Metal", new Vector4(mMin, mMax));
	remapMat.SetVector("_Smooth", new Vector4(sMin, sMax));
	var rt = RenderTexture.GetTemporary(mask.width, mask.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
	Graphics.Blit(mask, rt, remapMat);
	var tex = new Texture2D(mask.width, mask.height, TextureFormat.RGBA32, false, true);
	var prev = RenderTexture.active;
	RenderTexture.active = rt;
	tex.ReadPixels(new Rect(0, 0, mask.width, mask.height), 0, 0);
	RenderTexture.active = prev;
	RenderTexture.ReleaseTemporary(rt);
	File.WriteAllBytes(outPath, tex.EncodeToPNG());
	UnityEngine.Object.DestroyImmediate(tex);
	AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
	var src = (TextureImporter)AssetImporter.GetAtPath(maskPath);
	var dst = (TextureImporter)AssetImporter.GetAtPath(outPath);
	var settings = new TextureImporterSettings();
	src.ReadTextureSettings(settings);
	dst.SetTextureSettings(settings);
	dst.sRGBTexture = false;
	dst.maxTextureSize = src.maxTextureSize;
	dst.textureCompression = src.textureCompression;
	dst.SaveAndReimport();
	log.AppendLine($"    baked {outPath} metal {mMin:F3}-{mMax:F3} smooth {sMin:F3}-{sMax:F3}");
	return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
}

// ---------- graph keywords ----------
var graphKeywordCache = new Dictionary<string, HashSet<string>>();
HashSet<string> GraphKeywords(Shader s) {
	string path = AssetDatabase.GetAssetPath(s);
	if (graphKeywordCache.TryGetValue(path, out var set)) return set;
	set = new HashSet<string>();
	if (path.EndsWith(".shadergraph")) {
		string text = File.ReadAllText(path);
		foreach (Match block in Regex.Matches(text, @"\{[^{}]*""m_Type"": ""UnityEditor\.ShaderGraph\.ShaderKeyword""[^{}]*\}", RegexOptions.Singleline)) {
			var over = Regex.Match(block.Value, @"""m_OverrideReferenceName"": ""([^""]*)""").Groups[1].Value;
			var def = Regex.Match(block.Value, @"""m_DefaultReferenceName"": ""([^""]*)""").Groups[1].Value;
			string reference = string.IsNullOrEmpty(over) ? def : over;
			if (!string.IsNullOrEmpty(reference)) { set.Add(reference); set.Add(reference + "_ON"); }
			foreach (Match entry in Regex.Matches(block.Value, @"""referenceName"": ""([^""]*)""")) set.Add(reference + "_" + entry.Groups[1].Value);
		}
	}
	graphKeywordCache[path] = set;
	return set;
}

void KeepOnlyGraphKeywords(Material m) {
	var keep = GraphKeywords(m.shader);
	var dropped = m.shaderKeywords.Where(k => !keep.Contains(k)).ToArray();
	m.shaderKeywords = m.shaderKeywords.Where(k => keep.Contains(k)).ToArray();
	if (dropped.Length > 0) log.AppendLine("    dropped keywords " + string.Join(" ", dropped));
}

// ---------- material list ----------
var materials = new List<Material>();
foreach (var line in File.ReadAllLines(SP + "demo_mats.txt")) {
	var path = line.Split('\t')[0];
	if (path.Length == 0) continue;
	var m = AssetDatabase.LoadAssetAtPath<Material>(path);
	if (m != null) materials.Add(m);
}
var embedded = new List<Material>();
foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
	foreach (var m in r.sharedMaterials)
		if (m != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m)) && !embedded.Contains(m)) { embedded.Add(m); log.AppendLine($"embedded material {m.name} [{m.shader.name}] on {r.name}"); }
materials.AddRange(embedded);

int lit = 0, unlit = 0, decal = 0, graph = 0, skipped = 0, failed = 0;
string donePath = SP + "s3_done.txt";
var done = new HashSet<string>(File.Exists(donePath) ? File.ReadAllLines(donePath) : new string[0]);
foreach (var m in materials) {
	string key = AssetDatabase.GetAssetPath(m) + "|" + m.name;
	if (done.Contains(key)) { skipped++; continue; }
	try {
	string shaderName = m.shader.name;
	if (shaderName == "HDRP/Lit") {
		var baseMap = m.GetTexture("_BaseColorMap"); var baseColor = m.GetColor("_BaseColor");
		var scale = m.GetTextureScale("_BaseColorMap"); var offset = m.GetTextureOffset("_BaseColorMap");
		var normal = m.GetTexture("_NormalMap"); float normalScale = m.GetFloat("_NormalScale");
		var mask = m.GetTexture("_MaskMap");
		float metallic = m.GetFloat("_Metallic"), smoothness = m.GetFloat("_Smoothness");
		float mMin = m.GetFloat("_MetallicRemapMin"), mMax = m.GetFloat("_MetallicRemapMax");
		float sMin = m.GetFloat("_SmoothnessRemapMin"), sMax = m.GetFloat("_SmoothnessRemapMax");
		float aoMin = m.GetFloat("_AORemapMin"), aoMax = m.GetFloat("_AORemapMax");
		var emissive = m.GetColor("_EmissiveColor"); var emissiveMap = m.GetTexture("_EmissiveColorMap"); float weight = m.GetFloat("_EmissiveExposureWeight");
		float surface = m.GetFloat("_SurfaceType"), blend = m.GetFloat("_BlendMode");
		bool clip = m.GetFloat("_AlphaCutoffEnable") == 1f; float cutoff = m.GetFloat("_AlphaCutoff");
		bool doubleSided = m.GetFloat("_DoubleSidedEnable") == 1f; float sort = m.GetFloat("_TransparentSortPriority");
		float preserve = m.HasProperty("_EnableBlendModePreserveSpecularLighting") ? m.GetFloat("_EnableBlendModePreserveSpecularLighting") : 1f;
		var gi = m.globalIlluminationFlags; bool instancing = m.enableInstancing; bool dsgi = m.doubleSidedGI;
		bool needsBake = mask != null && (mMin > 0.001f || mMax < 0.999f || sMin > 0.001f);
		Texture metalMap = needsBake ? BakeMask(m, mask, mMin, mMax, sMin, sMax) : mask;

		m.shader = urpLit;
		m.shaderKeywords = new string[0];
		m.SetTexture("_BaseMap", baseMap); m.SetColor("_BaseColor", baseColor);
		m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset);
		m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", normalScale);
		m.SetFloat("_WorkflowMode", 1f);
		m.SetFloat("_SmoothnessTextureChannel", 0f);
		if (mask != null) {
			m.SetTexture("_MetallicGlossMap", metalMap);
			m.SetFloat("_Smoothness", needsBake ? 1f : sMax);
			m.SetTexture("_OcclusionMap", mask);
			m.SetFloat("_OcclusionStrength", Mathf.Clamp01(1f - aoMin));
		}
		else {
			m.SetTexture("_MetallicGlossMap", null);
			m.SetFloat("_Metallic", metallic);
			m.SetFloat("_Smoothness", smoothness);
			m.SetTexture("_OcclusionMap", null);
		}
		Color emission = emissive * Mathf.Lerp(1f, K, weight);
		bool emits = emission.maxColorComponent > 0f;
		m.SetColor("_EmissionColor", new Color(emission.r, emission.g, emission.b, 1f));
		m.SetTexture("_EmissionMap", emissiveMap);
		SetSurface(m, surface, HdBlendToUrp(blend), clip, cutoff, doubleSided, sort);
		m.SetFloat("_BlendModePreserveSpecular", preserve);
		m.globalIlluminationFlags = EmissionFlags(gi, emits);
		m.enableInstancing = instancing; m.doubleSidedGI = dsgi;
		litGui.ValidateMaterial(m);
		if (emits) log.AppendLine($"  lit {m.name} emission {emissive} -> {emission} gi={m.globalIlluminationFlags} kw={string.Join(" ", m.shaderKeywords)}");
		if (surface == 1f) log.AppendLine($"  lit {m.name} transparent blend={m.GetFloat("_Blend")} q={m.renderQueue}");
		lit++;
	}
	else if (shaderName == "HDRP/Unlit") {
		var map = m.GetTexture("_UnlitColorMap"); var color = m.GetColor("_UnlitColor");
		var scale = m.GetTextureScale("_UnlitColorMap"); var offset = m.GetTextureOffset("_UnlitColorMap");
		var emissive = m.GetColor("_EmissiveColor"); var emissiveMap = m.GetTexture("_EmissiveColorMap"); float weight = m.GetFloat("_EmissiveExposureWeight");
		float surface = m.GetFloat("_SurfaceType"), blend = m.GetFloat("_BlendMode");
		bool clip = m.GetFloat("_AlphaCutoffEnable") == 1f; float cutoff = m.GetFloat("_AlphaCutoff");
		bool doubleSided = m.GetFloat("_DoubleSidedEnable") == 1f; float sort = m.GetFloat("_TransparentSortPriority");
		Color emission = emissive * Mathf.Lerp(1f, K, weight);
		Color linear = color.linear + new Color(emission.r, emission.g, emission.b, 0f);
		Color finalColor = new Color(Mathf.LinearToGammaSpace(linear.r), Mathf.LinearToGammaSpace(linear.g), Mathf.LinearToGammaSpace(linear.b), color.a);
		m.shader = urpUnlit;
		m.shaderKeywords = new string[0];
		m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", finalColor);
		m.SetTextureScale("_BaseMap", scale); m.SetTextureOffset("_BaseMap", offset);
		SetSurface(m, surface, HdBlendToUrp(blend), clip, cutoff, doubleSided, sort);
		unlitGui.ValidateMaterial(m);
		log.AppendLine($"  unlit {m.name} color {color} emission {emissive}(map={(emissiveMap ? emissiveMap.name : "-")}, w={weight}) -> {finalColor} map={(map ? map.name : "-")}");
		unlit++;
	}
	else if (shaderName == "HDRP/Decal") {
		float drawOrder = m.GetFloat("_DrawOrder");
		m.shader = decalShader;
		m.shaderKeywords = new string[0];
		m.enableInstancing = true;
		if (m.HasProperty("_DrawOrder")) m.SetFloat("_DrawOrder", drawOrder);
		m.renderQueue = -1;
		log.AppendLine($"  decal {m.name} base={m.GetColor("_BaseColor")} map={(m.GetTexture("_BaseColorMap") ? m.GetTexture("_BaseColorMap").name : "-")} blend={m.GetFloat("_DecalBlend")} order={drawOrder} hasDrawOrder={m.HasProperty("_DrawOrder")}");
		decal++;
	}
	else if (AssetDatabase.GetAssetPath(m.shader).EndsWith(".shadergraph")) {
		bool isLit = shaderName == "Frauma/FraumaLit" || shaderName == "Shader Graphs/DissolveShader" || shaderName == "Shader Graphs/BulbShader";
		bool isUnlit = shaderName == "Frauma/FraumaUnlit" || shaderName == "Shader Graphs/GameplayCursor";
		bool hdSurface = m.HasProperty("_SurfaceType");
		float surface = hdSurface ? m.GetFloat("_SurfaceType") : 0f, blend = m.HasProperty("_BlendMode") ? m.GetFloat("_BlendMode") : 0f;
		bool clip = m.HasProperty("_AlphaCutoffEnable") && m.GetFloat("_AlphaCutoffEnable") == 1f;
		float cutoff = m.HasProperty("_AlphaCutoff") ? m.GetFloat("_AlphaCutoff") : 0.5f;
		bool doubleSided = m.HasProperty("_DoubleSidedEnable") && m.GetFloat("_DoubleSidedEnable") == 1f;
		float sort = m.HasProperty("_TransparentSortPriority") ? m.GetFloat("_TransparentSortPriority") : 0f;
		KeepOnlyGraphKeywords(m);
		if (m.HasProperty("_Emissive_Color")) {
			var e = m.GetColor("_Emissive_Color");
			m.SetColor("_Emissive_Color", new Color(e.r * K, e.g * K, e.b * K, e.a));
			log.AppendLine($"    {m.name} _Emissive_Color {e} -> {m.GetColor("_Emissive_Color")}");
		}
		if (m.HasProperty("_Emissive_Power")) {
			float p = m.GetFloat("_Emissive_Power");
			m.SetFloat("_Emissive_Power", p * K);
			log.AppendLine($"    {m.name} _Emissive_Power {p} -> {p * K}");
		}
		if (isLit || isUnlit) {
			if (hdSurface) SetSurface(m, surface, HdBlendToUrp(blend), clip, cutoff, doubleSided, sort);
			m.renderQueue = -1;
			(isLit ? sgLitGui : sgUnlitGui).ValidateMaterial(m);
		}
		else if (shaderName == "Shader Graphs/BlobShadowShader") {
			m.enableInstancing = true;
			m.renderQueue = -1;
		}
		else if (shaderName == "Shader Graphs/Simple Water") {
			m.renderQueue = -1;
		}
		log.AppendLine($"  graph {m.name} [{shaderName}] surf={(m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1)} clip={(m.HasProperty("_AlphaClip") ? m.GetFloat("_AlphaClip") : -1)} q={m.renderQueue} kw={string.Join(" ", m.shaderKeywords)}");
		graph++;
	}
	else { skipped++; continue; }
	EditorUtility.SetDirty(m);
	File.AppendAllText(donePath, key + "\n");
	}
	catch (Exception ex) { failed++; log.AppendLine($"  FAILED {m.name}: {ex.GetType().Name} {ex.Message}"); }
}

UnityEngine.Object.DestroyImmediate(remapMat);
UnityEngine.Object.DestroyImmediate(remapShader);
AssetDatabase.SaveAssets();
if (embedded.Count > 0) { EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()); }
log.AppendLine($"lit={lit} unlit={unlit} decal={decal} graph={graph} skipped={skipped} failed={failed}");
File.WriteAllText(SP + "s3_log.txt", log.ToString());
return log.ToString();
