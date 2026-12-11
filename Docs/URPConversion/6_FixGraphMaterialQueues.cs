using UnityEngine; using UnityEditor; using System; using System.Linq; using System.Text; using System.IO;
var sb = new StringBuilder();
Type FindType(string n) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(t => t != null);
var lit = (ShaderGUI)Activator.CreateInstance(FindType("UnityEditor.ShaderGraphLitGUI"), true);
var unlit = (ShaderGUI)Activator.CreateInstance(FindType("UnityEditor.ShaderGraphUnlitGUI"), true);
string[] litShaders = { "FRAUMA/FraumaLit", "Shader Graphs/DissolveShader", "Shader Graphs/BulbShader" };
string[] unlitShaders = { "FRAUMA/FraumaUnlit", "Shader Graphs/GameplayCursor" };
foreach (var line in File.ReadAllLines("C:/Users/Derin/AppData/Local/Temp/claude/69f6323a33aba32e/24ef6d22-286c-43f6-bdd4-1569ebee8e59/scratchpad/demo_mats.txt")) {
  var m = AssetDatabase.LoadAssetAtPath<Material>(line.Split('\t')[0]); if (!m) continue;
  bool isLit = litShaders.Contains(m.shader.name), isUnlit = unlitShaders.Contains(m.shader.name);
  if (!isLit && !isUnlit) continue;
  float before = m.HasProperty("_QueueControl") ? m.GetFloat("_QueueControl") : -99;
  m.SetFloat("_QueueControl", 0f);
  (isLit ? lit : unlit).ValidateMaterial(m);
  EditorUtility.SetDirty(m);
  sb.AppendLine($"{m.name} [{m.shader.name}] qc {before}->{m.GetFloat("_QueueControl")} surf={m.GetFloat("_Surface")} blend={m.GetFloat("_Blend")} clip={m.GetFloat("_AlphaClip")} cull={m.GetFloat("_Cull")} q={m.renderQueue} kw={string.Join(" ", m.shaderKeywords)}");
}
AssetDatabase.SaveAssets();
return sb.ToString();
