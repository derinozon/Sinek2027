using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace Frauma.Sinek.Editor {
	[CustomEditor(typeof(VideoLightSync))]
	public class VideoLightSyncEditor : UnityEditor.Editor {
		public override void OnInspectorGUI() {
			DrawDefaultInspector();

			EditorGUILayout.Space(10);
			EditorGUILayout.LabelField("Light Data Tools", EditorStyles.boldLabel);

			if (GUILayout.Button("Convert JSON → LightColorData")) {
				ConvertJsonToScriptableObject((VideoLightSync)target);
			}
		}

		private void ConvertJsonToScriptableObject(VideoLightSync sync) {
			string jsonPath = EditorUtility.OpenFilePanel("Select average_colors.json", Application.dataPath, "json");
			if (string.IsNullOrEmpty(jsonPath)) return;

			string jsonText = File.ReadAllText(jsonPath);
			if (string.IsNullOrWhiteSpace(jsonText)) {
				Debug.LogError("JSON file is empty or invalid!");
				return;
			}

			// Deserialize directly into a list of RGB structs
			List<FrameColor> frameColors = JsonUtility.FromJson<FrameColorArray>("{\"colors\":" + jsonText + "}").colors;
			if (frameColors == null || frameColors.Count == 0) {
				Debug.LogError("Failed to parse JSON: no colors found!");
				return;
			}

			// Convert to Unity Color32 list
			List<Color32> colors = new List<Color32>(frameColors.Count);
			foreach (var fc in frameColors)
				colors.Add(new Color32((byte)fc.r, (byte)fc.g, (byte)fc.b, 255));

			// Ask where to save
			string savePath = EditorUtility.SaveFilePanelInProject(
				"Save LightColorData",
				Path.GetFileNameWithoutExtension(jsonPath) + "_LightColorData",
				"asset",
				"Select where to save the generated ScriptableObject."
			);
			if (string.IsNullOrEmpty(savePath)) return;

			var asset = ColorData.Create(colors);
			AssetDatabase.CreateAsset(asset, savePath);
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();

			// Assign the created asset to the VideoLightSync component automatically
			var field = typeof(VideoLightSync)
				.GetField("lightDataJson", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			if (field != null) {
				field.SetValue(sync, null); // clear JSON
			}

			var soField = typeof(VideoLightSync)
				.GetField("lightColorData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			if (soField != null) {
				soField.SetValue(sync, asset);
			}

			EditorUtility.SetDirty(sync);
			Debug.Log($"Converted JSON to ScriptableObject with {colors.Count} frames.\nSaved at: {savePath}");
		}

		// Mirror of your JSON structure for deserialization
		[System.Serializable]
		private class FrameColor {
			public int r;
			public int g;
			public int b;
		}

		[System.Serializable]
		private class FrameColorArray {
			public List<FrameColor> colors;
		}
	}
}
