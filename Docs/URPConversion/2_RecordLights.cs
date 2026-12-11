using UnityEngine; using UnityEditor; using UnityEngine.Rendering.HighDefinition; using System.Text; using System.Globalization;
var sb = new StringBuilder();
var ci = CultureInfo.InvariantCulture;
foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include)) {
  var hd = l.GetComponent<HDAdditionalLightData>();
  if (hd == null) { sb.AppendLine("NOHD\t" + GlobalObjectId.GetGlobalObjectIdSlow(l)); continue; }
  var fake = l.GetComponent<Frauma.Core.FakeVolumetric>();
  sb.AppendLine(string.Join("\t", new string[] {
    GlobalObjectId.GetGlobalObjectIdSlow(l).ToString(), AnimationUtility.CalculateTransformPath(l.transform, null),
    l.type.ToString(), l.intensity.ToString("R", ci), l.lightmapBakeType.ToString(), l.enabled ? "1" : "0", l.shadows.ToString(),
    hd.affectDiffuse ? "1" : "0", hd.affectSpecular ? "1" : "0", hd.lightDimmer.ToString("R", ci),
    hd.affectsVolumetric ? "1" : "0", hd.volumetricDimmer.ToString("R", ci),
    hd.shadowResolution.level.ToString(), hd.shadowResolution.useOverride ? "1" : "0", hd.shadowResolution.@override.ToString(),
    fake != null ? "1" : "0", PrefabUtility.IsPartOfPrefabInstance(l) ? "1" : "0" }));
}
System.IO.File.WriteAllText("C:/Users/Derin/AppData/Local/Temp/claude/69f6323a33aba32e/24ef6d22-286c-43f6-bdd4-1569ebee8e59/scratchpad/lights.tsv", sb.ToString());
return sb.ToString().Split('\n').Length - 1 + " lights recorded";
