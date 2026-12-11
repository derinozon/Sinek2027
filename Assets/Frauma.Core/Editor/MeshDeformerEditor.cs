using UnityEngine;
using UnityEditor;

namespace Frauma.Core.Editor {
	[CustomEditor(typeof(MeshDeformer))]
	public class MeshDeformerEditor : UnityEditor.Editor {
		public override void OnInspectorGUI() {
			DrawDefaultInspector();

			MeshDeformer deformer = (MeshDeformer)target;
			EditorGUILayout.Space();
			using (new EditorGUILayout.HorizontalScope()) {
				if (GUILayout.Button("Deform")) {
					RecordUndo(deformer, "Deform Meshes");
					deformer.Deform();
				}
				if (GUILayout.Button("Revert")) {
					RecordUndo(deformer, "Revert Meshes");
					deformer.Revert();
				}
			}
		}

		static void RecordUndo(MeshDeformer deformer, string name) {
			Undo.RecordObject(deformer, name);
			if (deformer.targets == null)
				return;

			foreach (MeshFilter filter in deformer.targets) {
				if (filter != null)
					Undo.RecordObject(filter, name);
			}
		}
	}
}
