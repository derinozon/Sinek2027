using UnityEngine;
using UnityEditor;

namespace Frauma.Core.Editor {
	[CustomEditor(typeof(BoundingShape))]
	public class BoundingShapeEditor : UnityEditor.Editor {
		private const float MIN = 0.0001f;
		BoundingShape shape;

		protected virtual void OnEnable() => shape = (BoundingShape)target;

		public override void OnInspectorGUI() {
			serializedObject.Update();
			EditorGUILayout.PropertyField(serializedObject.FindProperty("shape"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("center"));

			if (shape.shape == BoundingShape.ShapeType.Box)
				EditorGUILayout.PropertyField(serializedObject.FindProperty("size"));
			else
				EditorGUILayout.PropertyField(serializedObject.FindProperty("radius"));

			serializedObject.ApplyModifiedProperties();
		}

		protected virtual void OnSceneGUI() {
			Transform t = shape.transform;
			Vector3 worldCenter = shape.WorldCenter;
			Quaternion worldRot = shape.WorldRotation;
			Vector3 worldScale = t.lossyScale;
			Handles.color = Color.cyan;

			if (shape.shape == BoundingShape.ShapeType.Box) {
				Vector3 scaledSize = Vector3.Scale(shape.size, worldScale);
				Vector3 half = scaledSize * 0.5f;

				Matrix4x4 prev = Handles.matrix;
				Handles.matrix = Matrix4x4.TRS(worldCenter, worldRot, Vector3.one);
				Handles.DrawWireCube(Vector3.zero, scaledSize);
				Handles.matrix = prev;

				void DrawResizeHandles(Vector3[] axes) {
					for (int i = 0; i < axes.Length; i++) {
						Vector3 localAxis = axes[i];
						Vector3 axisScale = new Vector3(
							Mathf.Abs(localAxis.x) > 0 ? worldScale.x : 1,
							Mathf.Abs(localAxis.y) > 0 ? worldScale.y : 1,
							Mathf.Abs(localAxis.z) > 0 ? worldScale.z : 1
						);

						Vector3 localHandlePos = Vector3.Scale(localAxis, half);
						Vector3 worldHandlePos = worldCenter + worldRot * localHandlePos;

						EditorGUI.BeginChangeCheck();
						float handleSize = HandleUtility.GetHandleSize(worldHandlePos) * 0.1f;
						Vector3 sliderDir = (worldRot * localAxis).normalized;
						Vector3 newHandlePos = Handles.Slider(worldHandlePos, sliderDir, handleSize, Handles.SphereHandleCap, 0);
						if (EditorGUI.EndChangeCheck()) {
							Undo.RecordObject(shape, "Resize Box");

							float delta = Vector3.Dot(newHandlePos - worldHandlePos, sliderDir);

							Vector3 newSize = shape.size;
							Vector3 newCenterWorld = shape.WorldCenter + sliderDir * (delta * 0.5f);

							if (Mathf.Abs(localAxis.x) > 0)
								newSize.x = Mathf.Max(MIN, shape.size.x + delta / worldScale.x);
							else if (Mathf.Abs(localAxis.y) > 0)
								newSize.y = Mathf.Max(MIN, shape.size.y + delta / worldScale.y);
							else
								newSize.z = Mathf.Max(MIN, shape.size.z + delta / worldScale.z);

							shape.size = newSize;
							shape.center = Quaternion.Inverse(t.rotation) * (newCenterWorld - t.position);
						}
					}
				}

				Vector3[] positiveAxes = { Vector3.right, Vector3.up, Vector3.forward };
				Vector3[] negativeAxes = { -Vector3.right, -Vector3.up, -Vector3.forward };
				DrawResizeHandles(positiveAxes);
				DrawResizeHandles(negativeAxes);
			}
			else {
				EditorGUI.BeginChangeCheck();
				float scaledRadius = shape.radius * Mathf.Max(worldScale.x, Mathf.Max(worldScale.y, worldScale.z));
				float newRadius = Handles.RadiusHandle(worldRot, worldCenter, scaledRadius);
				if (EditorGUI.EndChangeCheck()) {
					Undo.RecordObject(shape, "Resize Sphere");
					float scaleFactor = Mathf.Max(worldScale.x, Mathf.Max(worldScale.y, worldScale.z));
					shape.radius = Mathf.Max(MIN, newRadius / scaleFactor);
				}
			}
		}
	}
}