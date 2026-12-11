using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System;
using System.Linq;
using System.Text;
using System.Reflection;
using HD = UnityEngine.Rendering.HighDefinition;
using URP = UnityEngine.Rendering.Universal;

var log = new StringBuilder();
var hdAsm = typeof(HD.HDAdditionalLightData).Assembly;
var urpAsm = typeof(URP.UniversalRenderPipelineAsset).Assembly;
const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

string[] paths = {
	"Assets/Frauma.Sinek/Scenes/DEMO/DemoGlobalVolume.asset", "Assets/Frauma.Sinek/Scenes/DEMO/Corridor Volume Profile.asset",
	"Assets/Frauma.Sinek/Scenes/DEMO/VentProfile.asset", "Assets/Frauma.Sinek/Scenes/DEMO/Kitchen Profile.asset",
	"Assets/Frauma.Sinek/Scenes/DEMO/Livingroom Volume Profile.asset", "Assets/Frauma.Sinek/Scenes/DEMO/Bathroom Volume Profile.asset" };

object Value(VolumeParameter p) => p.GetType().GetProperty("value").GetValue(p);
void SetValue(VolumeParameter p, object v) { p.GetType().GetProperty("value").SetValue(p, v); p.overrideState = true; }
VolumeParameter Param(VolumeComponent c, string name) => c.GetType().GetField(name, F)?.GetValue(c) as VolumeParameter;

foreach (var path in paths) {
	var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
	log.AppendLine("## " + path);
	foreach (var hd in profile.components.ToList()) {
		if (hd == null || hd.GetType().Assembly != hdAsm) continue;
		string typeName = hd.GetType().Name;
		var urpType = urpAsm.GetType("UnityEngine.Rendering.Universal." + typeName);
		if (urpType == null || !typeof(VolumeComponent).IsAssignableFrom(urpType)) {
			log.AppendLine($"  drop {typeName}");
		}
		else if (profile.components.Any(c => c.GetType() == urpType)) {
			log.AppendLine($"  skip {typeName}: URP component already present");
		}
		else {
			var urp = (VolumeComponent)ScriptableObject.CreateInstance(urpType);
			urp.name = typeName;
			urp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
			urp.active = hd.active;
			var copied = new StringBuilder();
			foreach (var field in hd.GetType().GetFields(F)) {
				if (!(field.GetValue(hd) is VolumeParameter hp) || !hp.overrideState) continue;
				var up = Param(urp, field.Name);
				if (up == null) continue;
				object v = Value(hp);
				var target = up.GetType().GetProperty("value").PropertyType;
				if (v != null && v.GetType().IsEnum && target.IsEnum) {
					if (!Enum.GetNames(target).Contains(v.ToString())) continue;
					v = Enum.Parse(target, v.ToString());
				}
				else if (v != null && !target.IsAssignableFrom(v.GetType())) continue;
				SetValue(up, v);
				copied.Append(field.Name + " ");
			}
			if (hd is HD.Tonemapping) {
				((URP.Tonemapping)urp).mode.Override(URP.TonemappingMode.AgX);
				copied.Append("mode=AgX ");
			}
			if (hd is HD.Bloom hb) {
				var ub = (URP.Bloom)urp;
				var res = Param(hd, "m_Resolution"); var hq = Param(hd, "m_HighQualityFiltering");
				if (res != null && res.overrideState) { ub.downscale.Override(Value(res).ToString() == "Quarter" ? URP.BloomDownscaleMode.Quarter : URP.BloomDownscaleMode.Half); copied.Append("downscale "); }
				if (hq != null && hq.overrideState) { ub.highQualityFiltering.Override((bool)Value(hq)); copied.Append("highQualityFiltering "); }
				if (!ub.scatter.overrideState) ub.scatter.Override(0.7f);
			}
			if (hd is HD.MotionBlur) {
				var um = (URP.MotionBlur)urp;
				um.mode.Override(URP.MotionBlurMode.CameraAndObjects);
				um.quality.Override(URP.MotionBlurQuality.Medium);
				copied.Append($"(intensity clamped to {um.intensity.value}) mode quality ");
			}
			if (hd is HD.DepthOfField hdof) {
				var ud = (URP.DepthOfField)urp;
				if (hdof.focusMode.overrideState && hdof.focusMode.value == HD.DepthOfFieldMode.Manual) {
					ud.mode.Override(URP.DepthOfFieldMode.Gaussian);
					ud.gaussianStart.Override(hdof.farFocusStart.value);
					ud.gaussianEnd.Override(hdof.farFocusEnd.value);
					var farBlur = Param(hd, "m_FarMaxBlur");
					ud.gaussianMaxRadius.Override(Mathf.Clamp((float)Value(farBlur) / 8f, 0.5f, 1.5f));
					var hq = Param(hd, "m_HighQualityFiltering");
					ud.highQualitySampling.Override((bool)Value(hq));
					copied.Append($"Gaussian start={hdof.farFocusStart.value} end={hdof.farFocusEnd.value} radius={ud.gaussianMaxRadius.value} ");
				}
			}
			AssetDatabase.AddObjectToAsset(urp, profile);
			profile.components.Add(urp);
			log.AppendLine($"  {typeName} -> URP (active={urp.active}): {copied}");
		}
		profile.components.Remove(hd);
		UnityEngine.Object.DestroyImmediate(hd, true);
	}
	profile.isDirty = true;
	EditorUtility.SetDirty(profile);
	log.AppendLine("  now: " + string.Join(", ", profile.components.Select(c => c.GetType().Name)));
}
AssetDatabase.SaveAssets();
return log.ToString();
