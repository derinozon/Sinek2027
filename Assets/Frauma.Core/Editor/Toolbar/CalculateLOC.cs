using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;

namespace Frauma.Core.Editor {
	public class CountLinesOfCodeWithProgress {
		[MenuItem("Frauma/Core/CountLOC")]
		private static void CountLOC() {
			string projectPath = Application.dataPath;

			string[] GetFiles(bool onlyFrauma) {
				if (onlyFrauma) {
					return Directory.GetDirectories(Application.dataPath, "*", SearchOption.TopDirectoryOnly)
						.Where(f => Path.GetFileName(f)
						.StartsWith("Frauma"))
						.SelectMany(folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
						.ToArray();
				}
				else {
					return Directory.GetFiles(projectPath, "*.cs", SearchOption.AllDirectories);
				}
			}

			var allCsFiles = GetFiles(true);

			int totalLines = 0;
			int fileCount = allCsFiles.Length;

			for (int i = 0; i < fileCount; i++) {
				string filePath = allCsFiles[i];

				EditorUtility.DisplayProgressBar(
					"Counting Lines of Code",
					$"Processing {Path.GetFileName(filePath)} ({i + 1}/{fileCount})",
					(float)(i + 1) / fileCount
				);

				totalLines += File.ReadAllLines(filePath).Length;
			}

			EditorUtility.ClearProgressBar();

			Debug.Log($"Total C# lines of code in project: {totalLines} lines across {fileCount} files");
		}
	}
}