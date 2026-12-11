using UnityEditor;

namespace Frauma.Sinek.Editor {
	[CustomEditor(typeof(DraggableAffector), true)]
	[CanEditMultipleObjects]
	public class DraggableAffectorEditor : UnityEditor.Editor {
		SerializedProperty dragMode;
		SerializedProperty dragCollider;
		SerializedProperty dragZone;
		SerializedProperty dragHeight;
		SerializedProperty dragSettings;

		private readonly string[] excludeDraggableFields = { "dragMode", "dragCollider", "dragZone", "dragHeight", "dragSettings" };

		void OnEnable() {
			dragMode = serializedObject.FindProperty("dragMode");
			dragCollider = serializedObject.FindProperty("dragCollider");
			dragZone = serializedObject.FindProperty("dragZone");
			dragHeight = serializedObject.FindProperty("dragHeight");
			dragSettings = serializedObject.FindProperty("dragSettings");
		}

		public override void OnInspectorGUI() {
			serializedObject.Update();

			DrawPropertiesExcluding(serializedObject, excludeDraggableFields);

			EditorGUILayout.Space(10);
			EditorGUILayout.LabelField("Draggable Settings", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(dragSettings);
			EditorGUILayout.PropertyField(dragMode);

			var mode = (DraggableAffector.DragMode)dragMode.enumValueIndex;

			EditorGUI.indentLevel++;

			// TODO: Refactored, move to sampler after demo
			// switch (mode) {
			// 	case DraggableAffector.DragMode.Classic:
			// 		break;

			// 	case DraggableAffector.DragMode.RandomSurface:
			// 		EditorGUILayout.PropertyField(dragCollider);
			// 		EditorGUILayout.PropertyField(dragZone);
			// 		break;

			// 	case DraggableAffector.DragMode.HeightBased:
			// 		EditorGUILayout.PropertyField(dragCollider);
			// 		EditorGUILayout.PropertyField(dragHeight);
			// 		break;

			// 	case DraggableAffector.DragMode.Raycast:
			// 		EditorGUILayout.PropertyField(dragCollider);
			// 		break;
			// }

			EditorGUI.indentLevel--;

			serializedObject.ApplyModifiedProperties();
		}
	}
}