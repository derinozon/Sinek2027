using UnityEngine;
using System.Collections.Generic;
using Frauma.Core;

namespace Frauma.Sinek {
	[System.Serializable]
	public class SurfaceSampler {

		public enum SampleMode {
			RandomSurface,
			HeightBased
		}

		public SampleMode sampleMode;

		public Collider sampleCollider;
		public BoundingShape sampleZone;
		[Range(-1f, 1f)]public float sampleHeight = 0.3f;

		public Vector3[] GetFlyLandingPoints(int n) {
			var points = GetRandomPointWithMode(n);
			var flies = FlyController.Instance.flyManager.Flies;

			int count = Mathf.Min(points.Length, flies.Count);

			for (int i = 0; i < count; i++) {
				var ray = new Ray(flies[i].position, points[i] - flies[i].position);

				if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, LayerMask.GetMask("Affector"))) {
					points[i] = hit.point;
				}
				else {
					Debug.LogWarning($"Raycast failed for fly index {i}");
				}
			}

			return points;
		}

		public Transform SpawnFlyTargets(Vector3[] points) {
			if (points == null || points.Length == 0) {
				Debug.LogWarning("No points provided to SpawnFlyTargets.");
				return  null;
			}

			var pointsParent = new GameObject("[TempFlyPosParent]").transform;
			pointsParent.SetParent(sampleCollider.transform, false);
			var flies = FlyController.Instance.flyManager.Flies;
			int count = Mathf.Min(points.Length, flies.Count);

			for (int i = 0; i < count; i++) {
				var tempT = new GameObject("[TempFlyPos]").transform;
				tempT.SetParent(pointsParent, false);
				tempT.position = points[i];

				flies[i].target = tempT;
			}
			return pointsParent;
		}

		public void RaycastSampleFlyLandingSurface(int n) {
			var points = GetFlyLandingPoints(n);
			SpawnFlyTargets(points);
		}

		private Vector3[] GetRandomPointWithMode(int n) => sampleMode switch {
			SampleMode.HeightBased => sampleCollider.GetRandomPointsOnSurface(n, sampleHeight),
			SampleMode.RandomSurface when sampleZone != null => sampleCollider.GetRandomPointsOnSurface(n, sampleZone),
			_ => new Vector3[] { }
		};

		public void RenderGizmos() {
			if (sampleCollider == null) return;

			// Debug random point functions
			foreach (var point in GetRandomPointWithMode(3)) {
				Gizmos.DrawSphere(point, 0.02f);
			}
		}
	}
}