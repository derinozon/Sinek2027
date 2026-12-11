using UnityEditor;
using UnityEngine;

namespace Frauma.Sinek.Editor {
	[CustomEditor(typeof(SplineMarker))]
	public class SplineMarkerEditor : UnityEditor.Editor {

		private SerializedProperty markerType, splineEvent, splineManager, splinePosition, continuous, eventEnd;

		void OnEnable() {
			markerType = serializedObject.FindProperty("markerType");
			splinePosition = serializedObject.FindProperty("splinePosition");
			splineManager = serializedObject.FindProperty("splineManager");
			splineEvent = serializedObject.FindProperty("splineEvent");
			continuous = serializedObject.FindProperty("continuous");
			eventEnd = serializedObject.FindProperty("eventEnd");
		}

		public override void OnInspectorGUI() {
			serializedObject.Update();

			var marker = (SplineMarker)target;

			EditorGUILayout.PropertyField(markerType);
			EditorGUILayout.PropertyField(splineManager);
			EditorGUI.BeginChangeCheck();
			EditorGUILayout.PropertyField(splinePosition);
			if (EditorGUI.EndChangeCheck()) {
				marker.SnapToPosition();
			}
			if (marker.markerType == SplineMarker.MarkerType.Event) {
				EditorGUILayout.PropertyField(continuous, true);
				if (marker.continuous) {
					if (marker.eventEnd < marker.splinePosition) {
						marker.eventEnd = marker.splinePosition;
					}
					EditorGUILayout.PropertyField(eventEnd, true);
				}
				EditorGUILayout.PropertyField(splineEvent, true);
			}

			EditorGUILayout.Space();

			if (GUILayout.Button("Snap To Nearest Spline")) {
				marker.SnapToSpline();
			}

			serializedObject.ApplyModifiedProperties();
		}
	}
}
