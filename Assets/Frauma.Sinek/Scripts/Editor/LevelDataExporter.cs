using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Frauma.Sinek.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="LevelDataExporter"]/*'/>
	public static class LevelDataExporter {

		private const string OutputFileName = "LevelBounds.txt";

		[MenuItem("Frauma/Export Level Bounds")]
		public static void Export() {
			var sb = new StringBuilder();

			sb.AppendLine("# Floor / ceiling (LevelData default authoring values)");
			foreach (var guid in AssetDatabase.FindAssets("t:LevelData")) {
				var path = AssetDatabase.GUIDToAssetPath(guid);
				var data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
				if (data == null) continue;
				sb.AppendLine($"{data.name}\tfloor={data.defaultLevelFloor}\tceiling={data.defaultLevelCeiling}");
			}

			sb.AppendLine();
			sb.AppendLine("# Room 3D bounds (RoomGraph nodes, world space)");
			foreach (var guid in AssetDatabase.FindAssets("t:RoomGraph")) {
				var path = AssetDatabase.GUIDToAssetPath(guid);
				var graph = AssetDatabase.LoadAssetAtPath<RoomGraph>(path);
				if (graph == null) continue;
				sb.AppendLine($"[{graph.name}]");
				foreach (var node in graph.nodes) {
					if (node == null) continue;
					var name = string.IsNullOrEmpty(node.displayName) ? node.guid : node.displayName;
					var c = node.boundsCenter;
					var s = node.boundsSize;
					sb.AppendLine($"{name}\tcenter=({c.x}, {c.y}, {c.z})\tsize=({s.x}, {s.y}, {s.z})");
				}
			}

			var fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputFileName));
			File.WriteAllText(fullPath, sb.ToString());
			Debug.Log($"Exported level bounds to {fullPath}");
		}
	}
}
