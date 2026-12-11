using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frauma.Core.Editor {
	public class StrokeManagerWindow : EditorWindow {
		private bool doubleSided = true;
		private bool castShadows = false;
		private bool rendererEnabled = true;
		private bool isStatic = false;
		private float scaleInLightmap = 0.5f;

		[MenuItem("Frauma/Sinek/Stroke Manager")]
		public static void OpenWindow() {
			GetWindow<StrokeManagerWindow>("Stroke Manager");
		}

		private void OnGUI() {
			GUILayout.Label("Stroke Settings", EditorStyles.boldLabel);
			EditorGUILayout.Space();

			doubleSided = EditorGUILayout.Toggle("Double Sided", doubleSided);
			castShadows = EditorGUILayout.Toggle("Cast Shadows", castShadows);
			rendererEnabled = EditorGUILayout.Toggle("Renderer Enabled", rendererEnabled);
			isStatic = EditorGUILayout.Toggle("Static", isStatic);
			scaleInLightmap = EditorGUILayout.Slider("Scale In Lightmap", scaleInLightmap, 0f, 10f);

			EditorGUILayout.Space();

			if (GUILayout.Button("Apply")) {
				ApplySettings();
			}
		}

		private void ApplySettings() {
			var allObjects = FindObjectsByType<MeshRenderer>()
				.Where(x => x.name.Contains("Stroke"));

			int affectedCount = 0;

			foreach (var renderer in allObjects) {
				GameObject go = renderer.gameObject;

				Undo.RecordObject(renderer, "Apply Stroke Settings");
				Undo.RecordObject(go, "Apply Stroke Static Setting");

				renderer.shadowCastingMode = castShadows
					? ShadowCastingMode.On
					: ShadowCastingMode.Off;

				renderer.sharedMaterial.SetFloat("_DoubleSidedEnable", doubleSided ? 1f : 0f);
				renderer.receiveShadows = castShadows;
				renderer.enabled = rendererEnabled;
				// go.isStatic = isStatic;

				StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
				flags |= StaticEditorFlags.ContributeGI;
				if (isStatic)
					flags |= StaticEditorFlags.ContributeGI;
				else
					flags &= ~StaticEditorFlags.ContributeGI;

				GameObjectUtility.SetStaticEditorFlags(go, flags);
				renderer.scaleInLightmap = scaleInLightmap;

				EditorUtility.SetDirty(renderer);
				EditorUtility.SetDirty(go);

				affectedCount++;
			}

			Debug.Log($"Stroke Manager applied settings to {affectedCount} object(s).");
		}
	}
}
