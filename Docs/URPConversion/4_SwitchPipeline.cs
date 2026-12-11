using UnityEngine; using UnityEditor; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
string dir = "Assets/Frauma.Sinek/Settings/GraphicsSettings/URP/";
string r = "";
GraphicsSettings.defaultRenderPipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dir + "SinekDefault.asset");
string[] byLevel = { "SinekLow", "SinekMedium", "SinekHigh", "SinekExhibit" };
int current = QualitySettings.GetQualityLevel();
for (int i = 0; i < QualitySettings.count; i++) {
  if (QualitySettings.names[i] != new[]{"Low","Medium","High","Exhibition"}[i]) return "ABORT quality names differ: " + QualitySettings.names[i];
  QualitySettings.SetQualityLevel(i, false);
  QualitySettings.renderPipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(dir + byLevel[i] + ".asset");
  r += $"{QualitySettings.names[i]} -> {QualitySettings.renderPipeline.name}\n";
}
QualitySettings.SetQualityLevel(current, false);
AssetDatabase.SaveAssets();
return r + "current=" + QualitySettings.names[current] + " active=" + GraphicsSettings.currentRenderPipeline;
