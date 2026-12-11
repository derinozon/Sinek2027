using UnityEngine;

namespace Frauma.Sinek {
	[RequireComponent(typeof(SplineMarker))]
	public class SplineFollower : MonoBehaviour {

		public Vector3 Position => cachedTransform.position;
		public Vector3 Forward => cachedTransform.forward;

		public SplineManager splineManager;

		public float speedLimit = 2;
		public float moveSpeed = 1;

		public float SplinePosition => splinePosition;

		protected float splinePosition;
		protected Transform cachedTransform;
		private float previousSplinePosition;

		private SplineMarker[] eventMarkers;
		private SplineMarker[] blockerMarkers;
		private bool[] insideZone;

		protected virtual void Awake() {
			cachedTransform = transform;
			splinePosition = GetComponent<SplineMarker>().splinePosition;
			var markers = FindObjectsByType<SplineMarker>(FindObjectsInactive.Include);
			eventMarkers = FilterMarkers(markers, SplineMarker.MarkerType.Event);
			blockerMarkers = FilterMarkers(markers, SplineMarker.MarkerType.Blocker);
			insideZone = new bool[eventMarkers.Length];
		}

		private SplineMarker[] FilterMarkers(SplineMarker[] markers, SplineMarker.MarkerType type) {
			int count = 0;
			for (int i = 0; i < markers.Length; i++) {
				if (markers[i].markerType == type && markers[i].splineManager == splineManager) {
					count++;
				}
			}

			var filtered = new SplineMarker[count];
			int next = 0;
			for (int i = 0; i < markers.Length; i++) {
				if (markers[i].markerType == type && markers[i].splineManager == splineManager) {
					filtered[next++] = markers[i];
				}
			}
			return filtered;
		}

		protected virtual void Update() {
			HandleSplineMovement(cachedTransform);
			HandleSplineEvents();
		}

		protected void HandleSplineMovement(Transform t) {
			moveSpeed = Mathf.Clamp(moveSpeed, -speedLimit, speedLimit);
			previousSplinePosition = splinePosition;

			var next = splineManager.MoveAlongSpline(t, splinePosition, MoveStep);
			splinePosition = ConstrainSplinePosition(splinePosition, next);
			PlaceOnSpline(t, splinePosition);
		}

		// Distance travelled along the spline this frame. Overridden to hand steering authority to a
		// second spline during a blend.
		protected virtual float MoveStep => moveSpeed;

		// Positions the follower for the frame. Base drops it straight onto the spline; overrides may
		// blend it toward another path.
		protected virtual void PlaceOnSpline(Transform t, float pos) => splineManager.MoveToSplinePosition(t, pos);

		protected virtual float ConstrainSplinePosition(float from, float to) => EnforceBlockers(from, to);

		private float EnforceBlockers(float previous, float next) {
			var delta = splineManager.SplineDelta(previous, next);
			var movingForward = delta > 0f;

			foreach (var blocker in blockerMarkers) {
				if (!blocker.IsActive) continue;

				var b = blocker.splinePosition;
				if (!Crosses(previous, delta, b)) continue;

				if (movingForward) {
					// Debug.Log($"Forward\nPrevious :{previous}\nNext: {next}");
					return splineManager.NormalizeSplinePosition(b - 0.0001f);
				}
				else {
					// Debug.Log($"Backward\nPrevious :{previous}\nNext: {next}");
					return splineManager.NormalizeSplinePosition(b + 0.0001f);
				}
			}

			return next;
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="SplineFollower.Crosses"]/*'/>
		private static bool Crosses(float from, float delta, float point) {
			if (delta > 0f) {
				var ahead = Mathf.Repeat(point - from, 1f);
				return ahead > 0f && ahead <= delta;
			}
			if (delta < 0f) {
				var behind = Mathf.Repeat(from - point, 1f);
				return behind > 0f && behind <= -delta;
			}
			return false;
		}

		private void HandleSplineEvents() {
			var delta = splineManager.SplineDelta(previousSplinePosition, splinePosition);

			for (int i = 0; i < eventMarkers.Length; i++) {
				var evt = eventMarkers[i];

				if (evt.continuous) {
					HandleContinuousEvent(i);
				}
				else if (evt.IsActive) {
					HandleDiscreteEvent(evt, delta);
				}
			}
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="SplineFollower.HandleContinuousEvent"]/*'/>
		private void HandleContinuousEvent(int index) {
			var evt = eventMarkers[index];

			// 1. Establish the boundaries of the continuous zone (works regardless of if eventEnd > splinePosition or vice versa)
			float minBound = Mathf.Min(evt.splinePosition, evt.eventEnd);
			float maxBound = Mathf.Max(evt.splinePosition, evt.eventEnd);

			// 2. Check if the follower was inside the zone in the previous frame, and if it is inside now
			bool wasInside = insideZone[index];
			bool isInside = evt.IsActive && splinePosition >= minBound && splinePosition <= maxBound;
			insideZone[index] = isInside;

			// 3. Fire Classic Trigger Hooks based on entry/exit states
			if (!wasInside && isInside) {
				// Just entered the zone
				evt.splineEvent.OnActivate?.Invoke();
			}

			if (wasInside && !isInside) {
				// Just exited the zone
				evt.splineEvent.OnDeactivate?.Invoke();
			}

			// 4. Fire Continuous Event Frame-by-Frame
			if (isInside) {
				// Calculate a normalized 0 to 1 value representing where the follower is inside the zone
				float zoneLength = maxBound - minBound;
				float currentProgress = 0f;

				if (zoneLength > 0f) {
					// Evaluates progress from evt.splinePosition (0.0) towards evt.eventEnd (1.0)
					currentProgress = (splinePosition - evt.splinePosition) / (evt.eventEnd - evt.splinePosition);
				}

				// Invoke the continuous unity event, passing the internal progress ratio
				evt.splineEvent.OnContinous?.Invoke(currentProgress);
			}
		}

		private void HandleDiscreteEvent(SplineMarker evt, float delta) {
			if (!Crosses(previousSplinePosition, delta, evt.splinePosition)) return;

			// Moving forward activates, moving backward deactivates
			if (delta > 0f) {
				evt.splineEvent.OnActivate?.Invoke();
			}
			else {
				evt.splineEvent.OnDeactivate?.Invoke();
			}
		}

		protected void ResetPosition() => MovePosition(0f);

		public void MovePosition(float t) {
			var spline = splineManager.spline;
			cachedTransform.position = spline.EvaluatePosition(t);
			// Evaluate tangent at 0 gives wrong rotation
			Vector3 tangent = spline.EvaluateTangent(Mathf.Clamp(t, 0.0001f, 1f));
			if (tangent != Vector3.zero) {
				Quaternion targetRot = Quaternion.LookRotation(tangent.normalized, Vector3.up);
				cachedTransform.rotation = targetRot;
			}

			splinePosition = t;
		}
	}
}