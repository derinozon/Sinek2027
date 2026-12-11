using UnityEditor;
using UnityEngine;

namespace Frauma.Core.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeEditor"]/*'/>
	[CustomEditor(typeof(Lattice))]
	public class LatticeEditor : UnityEditor.Editor {
		private const float DotSize = 0.05f;
		private static readonly int handleHash = "LatticeHandle".GetHashCode();
		private static readonly Color handleColor = new Color(1f, 0.55f, 0.1f);

		private Lattice lattice;
		private bool[] selected;
		private Vector3[] handlePositions;
		private Vector3Int selectionResolution;
		private Quaternion toolRotation = Quaternion.identity;
		private Vector3 toolScale = Vector3.one;

		void OnEnable() => lattice = (Lattice)target;

		void OnDisable() => Tools.hidden = false;

		public override void OnInspectorGUI() {
			serializedObject.Update();
			EditorGUILayout.PropertyField(serializedObject.FindProperty("size"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("resolution"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("interpolation"));
			if (serializedObject.ApplyModifiedProperties())
				EditorApplication.QueuePlayerLoopUpdate();

			EditorGUILayout.Space();
			using (new EditorGUILayout.HorizontalScope()) {
				if (GUILayout.Button("Reset Handles")) {
					Undo.RecordObject(lattice, "Reset Lattice Handles");
					lattice.ResetHandles();
					EditorApplication.QueuePlayerLoopUpdate();
				}
				if (GUILayout.Button("Select All")) {
					SyncSelection();
					System.Array.Fill(selected, true);
					SceneView.RepaintAll();
				}
			}
		}

		void OnSceneGUI() {
			SyncSelection();
			Vector3 centroid = Vector3.zero;
			int selectedCount = 0;
			for (int i = 0; i < selected.Length; i++) {
				handlePositions[i] = lattice.GetHandleWorldPosition(Coords(i));
				if (selected[i]) {
					centroid += handlePositions[i];
					selectedCount++;
				}
			}

			DrawHandles();

			Tools.hidden = selectedCount > 0;
			if (selectedCount == 0)
				return;

			centroid /= selectedCount;
			Quaternion rotation = Tools.pivotRotation == PivotRotation.Local ? lattice.transform.rotation : Quaternion.identity;
			if (GUIUtility.hotControl == 0) {
				toolRotation = rotation;
				toolScale = Vector3.one;
			}

			switch (Tools.current) {
				case Tool.View:
				case Tool.None:
					break;
				case Tool.Rotate:
					RotateTool(centroid);
					break;
				case Tool.Scale:
					ScaleTool(centroid, rotation);
					break;
				default:
					MoveTool(centroid, rotation);
					break;
			}
		}

		void DrawHandles() {
			Event evt = Event.current;
			for (int i = 0; i < selected.Length; i++) {
				int id = GUIUtility.GetControlID(handleHash, FocusType.Passive);
				Vector3 position = handlePositions[i];
				float size = HandleUtility.GetHandleSize(position) * DotSize;
				switch (evt.GetTypeForControl(id)) {
					case EventType.Layout:
					case EventType.MouseMove:
						HandleUtility.AddControl(id, HandleUtility.DistanceToCircle(position, size));
						break;
					case EventType.MouseDown:
						if (evt.button == 0 && !evt.alt && HandleUtility.nearestControl == id) {
							if (evt.shift) {
								selected[i] = !selected[i];
							}
							else {
								System.Array.Clear(selected, 0, selected.Length);
								selected[i] = true;
							}
							evt.Use();
							HandleUtility.Repaint();
						}
						break;
					case EventType.Repaint:
						Handles.color = selected[i] ? Handles.selectedColor : HandleUtility.nearestControl == id && GUIUtility.hotControl == 0 ? Handles.preselectionColor : handleColor;
						Handles.DotHandleCap(id, position, Quaternion.identity, size, EventType.Repaint);
						break;
				}
			}
		}

		void MoveTool(Vector3 centroid, Quaternion rotation) {
			EditorGUI.BeginChangeCheck();
			Vector3 position = Handles.PositionHandle(centroid, rotation);
			if (EditorGUI.EndChangeCheck())
				TransformSelection("Move Lattice Handles", Matrix4x4.Translate(position - centroid));
		}

		void RotateTool(Vector3 centroid) {
			EditorGUI.BeginChangeCheck();
			Quaternion rotation = Handles.RotationHandle(toolRotation, centroid);
			if (!EditorGUI.EndChangeCheck())
				return;

			Quaternion delta = rotation * Quaternion.Inverse(toolRotation);
			toolRotation = rotation;
			TransformSelection("Rotate Lattice Handles", AboutPoint(centroid, Matrix4x4.Rotate(delta)));
		}

		void ScaleTool(Vector3 centroid, Quaternion rotation) {
			EditorGUI.BeginChangeCheck();
			Vector3 scale = Handles.ScaleHandle(toolScale, centroid, rotation, HandleUtility.GetHandleSize(centroid));
			if (!EditorGUI.EndChangeCheck())
				return;

			Vector3 ratio = new Vector3(Ratio(scale.x, toolScale.x), Ratio(scale.y, toolScale.y), Ratio(scale.z, toolScale.z));
			toolScale = scale;
			TransformSelection("Scale Lattice Handles", AboutPoint(centroid, Matrix4x4.Rotate(rotation) * Matrix4x4.Scale(ratio) * Matrix4x4.Rotate(Quaternion.Inverse(rotation))));
		}

		void TransformSelection(string undoName, Matrix4x4 matrix) {
			Undo.RecordObject(lattice, undoName);
			for (int i = 0; i < selected.Length; i++) {
				if (selected[i])
					lattice.SetHandleWorldPosition(Coords(i), matrix.MultiplyPoint3x4(handlePositions[i]));
			}
			EditorApplication.QueuePlayerLoopUpdate();
		}

		void SyncSelection() {
			Vector3Int resolution = lattice.Resolution;
			if (selected != null && selectionResolution == resolution)
				return;

			int count = resolution.x * resolution.y * resolution.z;
			selected = new bool[count];
			handlePositions = new Vector3[count];
			selectionResolution = resolution;
		}

		Vector3Int Coords(int index) {
			Vector3Int resolution = selectionResolution;
			return new Vector3Int(index % resolution.x, index / resolution.x % resolution.y, index / (resolution.x * resolution.y));
		}

		static float Ratio(float value, float previous) => previous == 0f ? 1f : value / previous;

		static Matrix4x4 AboutPoint(Vector3 point, Matrix4x4 matrix) => Matrix4x4.Translate(point) * matrix * Matrix4x4.Translate(-point);
	}
}
