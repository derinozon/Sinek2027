using UnityEngine;
using UnityEditor;
using System.Diagnostics;
using System.IO;

namespace Frauma.Core.Editor {
	public class SbsRender : EditorWindow {
		private SbsRenderData data;

		[MenuItem("Frauma/Core/SBS Render")]
		public static void ShowWindow() {
			GetWindow<SbsRender>("SBS Render");
		}

		private void OnGUI() {
			GUILayout.Label("SBS Render Settings", EditorStyles.boldLabel);

			data = (SbsRenderData)EditorGUILayout.ObjectField(
				"Render Data",
				data,
				typeof(SbsRenderData),
				false
			);

			EditorGUILayout.Space(10);

			GUI.enabled = data != null;

			if (GUILayout.Button("Generate")) {
				Generate();
			}

			GUI.enabled = true;
		}

		private void Generate() {
			if (data == null) {
				UnityEngine.Debug.LogError("No SbsRenderData assigned.");
				return;
			}

			var objs = Selection.objects;

			foreach (var obj in objs) {
				if (obj is Texture2D tex) {
					var texturePath = AssetDatabase.GetAssetPath(tex);
					var fullTexturePath = Path.GetFullPath(texturePath);

					var folder = Path.GetDirectoryName(fullTexturePath);
					var fileName = Path.GetFileNameWithoutExtension(fullTexturePath);

					if (data.takeBackup) {
						var backupFolder = Path.Combine(folder, "Backup");

						if (!Directory.Exists(backupFolder))
							Directory.CreateDirectory(backupFolder);

						var destFile = Path.Combine(backupFolder, Path.GetFileName(fullTexturePath));

						try {
							File.Copy(fullTexturePath, destFile, overwrite: true);
							UnityEngine.Debug.Log($"Backup saved: {destFile}");
						}
						catch (System.Exception ex) {
							UnityEngine.Debug.LogError($"Failed to backup texture: {ex.Message}");
						}
					}

					RunRenderCommand(
						data.exePath,
						data.shaderPath,
						data.inputGraph,
						data.inputNodeId,
						fullTexturePath,
						folder,
						fileName,
						data.outputFormat
					);

					AssetDatabase.Refresh();
				}
			}

			UnityEngine.Debug.Log("SBS Render Complete.");
		}

		private void RunRenderCommand(
			string executablePath,
			string shaderPath,
			string inputGraph,
			string inputNodeId,
			string texturePath,
			string outputPath,
			string outputName,
			string outputFormat) {
			string args =
				$"render --input \"{shaderPath}\" --input-graph {inputGraph} --set-entry \"{inputNodeId}@{texturePath}\" --output-path \"{outputPath}\" --output-name \"{outputName}\" --output-format {outputFormat}";

			var psi = new ProcessStartInfo {
				FileName = executablePath,
				Arguments = args,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			};

			var proc = new Process();
			proc.StartInfo = psi;

			proc.OutputDataReceived += (sender, e) => {
				if (!string.IsNullOrEmpty(e.Data)) {
					if (data.takeBackup) {
						string logFile = Path.Combine(outputPath, "Backup", "render_log.json");

						try {
							File.AppendAllText(logFile, e.Data + "\n");
						}
						catch (System.Exception ex) {
							UnityEngine.Debug.LogError("[SBS ERROR] Failed writing JSON log: " + ex.Message);
						}
					}
				}
			};

			proc.ErrorDataReceived += (sender, e) => {
				if (!string.IsNullOrEmpty(e.Data))
					UnityEngine.Debug.LogError("[SBS ERROR] " + e.Data);
			};

			proc.Start();
			proc.BeginOutputReadLine();
			proc.BeginErrorReadLine();
			proc.WaitForExit();
		}
	}
}
