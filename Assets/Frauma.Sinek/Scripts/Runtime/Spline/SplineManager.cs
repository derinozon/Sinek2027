using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace Frauma.Sinek {
	public class SplineManager : MonoBehaviour {
		public SplineContainer spline;

		[Tooltip("Which spline inside the container this manager drives. 0 is the first (main) spline.")]
		public int splineIndex;

		private float splineLength;

		public float SplineLength {
			get {
				if (splineLength <= 0f) {
					splineLength = spline.CalculateLength(splineIndex);
				}
				return splineLength;
			}
		}

		// The spline this manager drives; the container may hold several.
		public Spline ActiveSpline => spline[splineIndex];

		public bool IsClosed => ActiveSpline.Closed;

		void Start() {
			splineLength = spline.CalculateLength(splineIndex);
		}

		public Vector3 EvaluatePosition(float t) => spline.EvaluatePosition(splineIndex, t);

		public Vector3 EvaluateTangent(float t) => spline.EvaluateTangent(splineIndex, t);

		public float SplineDelta(float from, float to) {
			var delta = to - from;
			if (IsClosed) {
				if (delta > 0.5f) delta -= 1f;
				else if (delta < -0.5f) delta += 1f;
			}
			return delta;
		}

		public float NormalizeSplinePosition(float t) {
			if (!IsClosed) return Mathf.Clamp01(t);

			t %= 1f;
			return t < 0f ? t + 1f : t;
		}

		// Advances a normalized position by amount (units/sec), wrapping closed splines and clamping
		// open ones. Unlike MoveAlongSpline this moves no transform.
		public float AdvanceSplinePosition(float t, float amount) {
			return NormalizeSplinePosition(t + amount / SplineLength * Time.deltaTime);
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="SplineManager.Raycast"]/*'/>
		public bool Raycast(Ray ray, out float splinePosition, out Vector3 point) {
			splinePosition = 0f;
			point = default;

			var origin = new Vector2(ray.origin.x, ray.origin.z);
			var direction = new Vector2(ray.direction.x, ray.direction.z);
			if (direction.sqrMagnitude < 1e-8f) return false; // Ray points straight down.

			var samples = Samples;
			var nearest = float.MaxValue;
			var hit = false;

			for (var i = 0; i < samples.Length - 1; i++) {
				var a = new Vector2(samples[i].x, samples[i].z);
				var segment = new Vector2(samples[i + 1].x - a.x, samples[i + 1].z - a.y);

				var denominator = direction.x * segment.y - direction.y * segment.x;
				if (Mathf.Abs(denominator) < 1e-9f) continue; // Parallel to this segment.

				var diff = a - origin;
				var alongRay = (diff.x * segment.y - diff.y * segment.x) / denominator;
				var alongSegment = (diff.x * direction.y - diff.y * direction.x) / denominator;

				if (alongRay <= 0f || alongSegment < 0f || alongSegment > 1f) continue;
				if (alongRay >= nearest) continue;

				nearest = alongRay;
				splinePosition = (i + alongSegment) / (samples.Length - 1);
				hit = true;
			}

			if (!hit) return false;

			point = ray.origin + ray.direction * nearest;
			return true;
		}

		private Vector3[] samples;

		private Vector3[] Samples {
			get {
				if (samples == null) {
					samples = new Vector3[RaycastSamples + 1];
					for (var i = 0; i <= RaycastSamples; i++) {
						samples[i] = spline.EvaluatePosition(i / (float)RaycastSamples);
					}
				}
				return samples;
			}
		}

		private const int RaycastSamples = 256;

		[ContextMenu("Snap All Markers")]
		public void SnapAllMarkers() {
			var markers = FindObjectsByType<SplineMarker>();
			foreach (var marker in markers) {
				marker.SnapToSpline();
			}
		}

		public void MoveToSplinePosition(Transform target, float posInSpline, bool rotate = true) {
			target.position = spline.EvaluatePosition(splineIndex, posInSpline);

			if (rotate) {
				Vector3 tangent = spline.EvaluateTangent(splineIndex, posInSpline);
				if (tangent != Vector3.zero) {
					Quaternion targetRot = Quaternion.LookRotation(tangent.normalized, Vector3.up);
					target.rotation = targetRot;
					// target.rotation = Quaternion.Slerp(target.rotation, targetRot, Time.deltaTime * 5f);
				}
			}
		}

		public float MoveAlongSpline(Transform target, float posInSpline, float amount, bool rotate = true) {
			var splineT = posInSpline + amount / SplineLength * Time.deltaTime;
			if (!IsClosed) {
				splineT = Mathf.Clamp01(splineT);
			}
			else {
				if (splineT >= 1f) {
					splineT--;
				}
				else if (splineT <= 0f) {
					splineT++;
				}
			}
			MoveToSplinePosition(target, splineT, rotate);
			return splineT;
		}

		public Vector3 GetNearestWorldPosition(Vector3 point) => spline.transform.TransformPoint(GetNearestPosition(point));

		public Vector3 GetNearestPosition(Vector3 point) {
			SplineUtility.GetNearestPoint(ActiveSpline, point, out float3 temp, out _);
			return temp;
		}

		// Local position bugs
		// public float GetNearestPositionInSpline(Vector3 point) {
		// 	SplineUtility.GetNearestPoint(spline.Spline, point, out _, out float temp);
		// 	return temp;
		// }

		public float GetNearestPositionInSpline(Vector3 worldPoint) {
			Vector3 localPoint = spline.transform.InverseTransformPoint(worldPoint);
			SplineUtility.GetNearestPoint(ActiveSpline, localPoint, out _, out float t);
			return t;
		}
	}
}