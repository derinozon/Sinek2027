using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Linq;

namespace Frauma.Core.Editor {
	public class SceneSwitcherWindow : EditorWindow {
		private Vector2 scrollPos;
		private string[] scenePaths;
		private bool fraumaOnly = true;

		[MenuItem("Frauma/Core/SwitchScene")]
		public static void ShowWindow() {
			GetWindow<SceneSwitcherWindow>("Scene Switcher");
		}

		private void OnEnable() {
			RefreshSceneList();
		}

		private void RefreshSceneList() {
			scenePaths = AssetDatabase.FindAssets("t:Scene")
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => path.StartsWith("Assets")) // exclude Packages/
				.Where(path => !fraumaOnly || path.Split('/').Any(folder => folder.ToLower().Contains("frauma")))
				.OrderBy(path => Path.GetFileNameWithoutExtension(path))
				.ToArray();
		}

		private void OnGUI() {
			EditorGUILayout.LabelField("All Scenes in Project", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			bool newFraumaOnly = EditorGUILayout.Toggle("Frauma Only", fraumaOnly);
			if (newFraumaOnly != fraumaOnly) {
				fraumaOnly = newFraumaOnly;
				RefreshSceneList();
			}

			EditorGUILayout.Space();

			if (scenePaths == null || scenePaths.Length == 0) {
				EditorGUILayout.HelpBox("No scenes found matching the current filter.", MessageType.Warning);
				return;
			}

			scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

			foreach (var scenePath in scenePaths) {
				string sceneName = Path.GetFileNameWithoutExtension(scenePath);

				EditorGUILayout.BeginHorizontal();

				EditorGUILayout.LabelField(sceneName, GUILayout.MaxWidth(250));

				if (GUILayout.Button("Open", GUILayout.Width(80))) {
					if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) {
						EditorSceneManager.OpenScene(scenePath);
					}
				}

				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.EndScrollView();
		}
	}
}