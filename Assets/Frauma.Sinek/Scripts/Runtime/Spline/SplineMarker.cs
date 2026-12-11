using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.Events;

namespace Frauma.Sinek {
	public class SplineMarker : MonoBehaviour {

		public bool IsActive => this.enabled == true && gameObject.activeInHierarchy;

		public enum MarkerType {
			Blocker, Event, Follower
		}

		public MarkerType markerType;
		[Range(0, 1)] public float splinePosition;
		public SplineManager splineManager;

		// Spline Event fields
		public SplineEvent splineEvent;
		// Continoius fields
		public bool continuous;
		[Range(0, 1)] public float eventEnd;

		public void ResolveNullManager() {
			var allManagers = FindObjectsByType<SplineManager>(FindObjectsInactive.Include);
			var closestPoint = Mathf.Infinity;

			foreach (var mgr in allManagers) {
				var splinePos = mgr.GetNearestWorldPosition(transform.position);
				var dist = Vector3.Distance(transform.position, splinePos);

				if (dist < closestPoint) {
					closestPoint = dist;
					splineManager = mgr;
				}
			}
		}

		public void SnapToSpline() {
			if (splineManager == null) ResolveNullManager();

			float3 localPos = splineManager.spline.transform.InverseTransformPoint(transform.position);
			SplineUtility.GetNearestPoint(splineManager.ActiveSpline, localPos, out float3 nearestLocalPos, out float t);
			transform.position = splineManager.spline.transform.TransformPoint(nearestLocalPos);
			splinePosition = t;
		}

		public void SnapToPosition() {
			if (splineManager == null) ResolveNullManager();
			splineManager.MoveToSplinePosition(transform, splinePosition);
		}

#if UNITY_EDITOR
		void OnDrawGizmos() {
			// Select marker color
			switch (markerType) {
				case MarkerType.Blocker:
					Gizmos.color = Color.red;
					break;
				case MarkerType.Event:
					Gizmos.color = Color.green;
					break;
				case MarkerType.Follower:
					Gizmos.color = Color.yellow;
					break;
			}
			if (!IsActive) {
				Gizmos.color = Color.grey;
			}

			// Draw marker
			if (markerType == MarkerType.Blocker) {
				Gizmos.DrawCube(transform.position, Vector3.one * 0.025f);
			}
			else {
				Gizmos.DrawSphere(transform.position, 0.025f);
			}

			// Draw marker labels
			var style = new GUIStyle();
			style.normal.textColor = Gizmos.color;
			style.fontSize = 8;
			style.fontStyle = FontStyle.Bold;
			UnityEditor.Handles.Label(transform.position + Vector3.down * 0.07f, gameObject.name, style);
		}

		void OnDrawGizmosSelected() {
			// Draw continuous marker
			if (continuous) {
				if (splineManager == null) ResolveNullManager();
				Gizmos.color = Color.darkMagenta;
				UnityEditor.Handles.color = Color.magenta;
				var drawPos = new float3();
				splineManager.spline.Evaluate(eventEnd, out drawPos, out _, out _);
				Gizmos.DrawSphere(drawPos, 0.025f);
				UnityEditor.Handles.DrawDottedLine(transform.position, drawPos, 2f);
			}
			
		}
#endif
	}

	[System.Serializable]
	public struct SplineEvent {
		public UnityEvent OnActivate;
		public UnityEvent OnDeactivate;
		public UnityEvent<float> OnContinous;
	}
}