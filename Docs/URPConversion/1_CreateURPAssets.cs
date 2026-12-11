using UnityEngine; using UnityEditor; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using System.Text; using System.Reflection;
var sb = new StringBuilder();
const string dir = "Assets/Frauma.Sinek/Settings/GraphicsSettings/URP";
if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Frauma.Sinek/Settings/GraphicsSettings", "URP");
var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
var renderer = (UniversalRendererData)create.Invoke(null, new object[] { dir + "/SinekRenderer.asset", RendererType.UniversalRenderer, false, "Renderer" });
var rso = new SerializedObject(renderer);
void SetInt(SerializedObject so, string n, int v) { var p = so.FindProperty(n); if (p == null) { sb.AppendLine("NO PROP " + n); return; } p.intValue = v; }
void SetBool(SerializedObject so, string n, bool v) { var p = so.FindProperty(n); if (p == null) { sb.AppendLine("NO PROP " + n); return; } p.boolValue = v; }
void SetFloat(SerializedObject so, string n, float v) { var p = so.FindProperty(n); if (p == null) { sb.AppendLine("NO PROP " + n); return; } p.floatValue = v; }
SetInt(rso, "m_RenderingMode", (int)RenderingMode.ForwardPlus);
SetInt(rso, "m_CopyDepthMode", (int)CopyDepthMode.AfterOpaques);
rso.ApplyModifiedPropertiesWithoutUndo();
void AddFeature(ScriptableRendererFeature f, string name) {
  f.name = name;
  AssetDatabase.AddObjectToAsset(f, renderer);
  AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string g, out long id);
  var so = new SerializedObject(renderer);
  var list = so.FindProperty("m_RendererFeatures"); list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = f;
  var map = so.FindProperty("m_RendererFeatureMap"); map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
  so.ApplyModifiedPropertiesWithoutUndo();
}
AddFeature(ScriptableObject.CreateInstance<DecalRendererFeature>(), "Decal");
var tilt = ScriptableObject.CreateInstance<Frauma.Core.TiltShiftFeature>();
tilt.shader = Shader.Find("Hidden/Shader/TiltShift");
AddFeature(tilt, "TiltShift");
EditorUtility.SetDirty(renderer);
foreach (var n in new[] { "SinekDefault", "SinekLow", "SinekMedium", "SinekHigh", "SinekExhibit" }) {
  var asset = UniversalRenderPipelineAsset.Create(renderer);
  AssetDatabase.CreateAsset(asset, $"{dir}/{n}.asset");
  var so = new SerializedObject(asset);
  SetBool(so, "m_RequireDepthTexture", true);
  SetBool(so, "m_RequireOpaqueTexture", true);
  SetBool(so, "m_SupportsHDR", true);
  SetInt(so, "m_HDRColorBufferPrecision", (int)HDRColorBufferPrecision._64Bits);
  SetInt(so, "m_MSAA", (int)MsaaQuality.Disabled);
  SetInt(so, "m_LightProbeSystem", (int)LightProbeSystem.ProbeVolumes);
  SetInt(so, "m_ProbeVolumeSHBands", (int)ProbeVolumeSHBands.SphericalHarmonicsL1);
  SetInt(so, "m_ProbeVolumeMemoryBudget", (int)ProbeVolumeTextureMemoryBudget.MemoryBudgetMedium);
  SetBool(so, "m_SupportProbeVolumeGPUStreaming", true);
  SetInt(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.PerPixel);
  SetBool(so, "m_AdditionalLightShadowsSupported", true);
  SetInt(so, "m_AdditionalLightsShadowmapResolution", 4096);
  SetInt(so, "m_AdditionalLightsShadowResolutionTierLow", 512);
  SetInt(so, "m_AdditionalLightsShadowResolutionTierMedium", 1024);
  SetInt(so, "m_AdditionalLightsShadowResolutionTierHigh", 2048);
  SetBool(so, "m_SoftShadowsSupported", true);
  SetFloat(so, "m_ShadowDistance", 15f);
  SetBool(so, "m_ReflectionProbeBlending", true);
  SetBool(so, "m_ReflectionProbeBoxProjection", true);
  SetInt(so, "m_ColorGradingMode", (int)ColorGradingMode.HighDynamicRange);
  SetBool(so, "m_SupportsLightLayers", true);
  so.ApplyModifiedPropertiesWithoutUndo();
  EditorUtility.SetDirty(asset);
  sb.AppendLine("created " + n);
}
AssetDatabase.SaveAssets();
var check = new SerializedObject(renderer);
sb.AppendLine("renderer mode=" + check.FindProperty("m_RenderingMode").enumNames[check.FindProperty("m_RenderingMode").enumValueIndex] + " copyDepth=" + check.FindProperty("m_CopyDepthMode").enumNames[check.FindProperty("m_CopyDepthMode").enumValueIndex] + " features=" + renderer.rendererFeatures.Count + " postData=" + (renderer.postProcessData != null));
return sb.ToString();
