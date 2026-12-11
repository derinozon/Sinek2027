using UnityEngine;

namespace Frauma.Core {
	public static class Extensions {

		#region Camera Extensions

		public static bool IsPointOutsideFrustum(this Camera cam, Vector3 pos) {
			Vector3 vp = cam.WorldToViewportPoint(pos);
			return
				vp.z < 0f ||
				vp.x < 0f || vp.x > 1f ||
				vp.y < 0f || vp.y > 1f;
		}

		#endregion

		#region Collider Extensions

		public static Vector3[] GetRandomPointsOnSurface(this Collider col, int n, float height, int maxAttempts = 10000) {
			if (col == null || n <= 0) {
				Debug.LogWarning("Invalid arguments passed to GetRandomPointsOnSurface.");
				return new Vector3[0];
			}

			height = Mathf.Clamp(height, -1f, 1f);

			var points = new Vector3[n];
			int count = 0;
			int attempts = 0;

			var bounds = col.bounds;
			float minY = bounds.min.y;
			float maxY = bounds.max.y;
			float fullHeight = maxY - minY;

			// Height percentage magnitude
			float h = Mathf.Abs(height);

			// Compute allowed region
			float allowedMinY, allowedMaxY;

			if (height >= 0f) {
				// Positive → from top downward
				allowedMaxY = maxY;
				allowedMinY = Mathf.Lerp(maxY, minY, h);
			}
			else {
				// Negative → from bottom upward
				allowedMinY = minY;
				allowedMaxY = Mathf.Lerp(minY, maxY, h);
			}

			while (count < n && attempts < maxAttempts) {
				attempts++;

				Vector3 point = col.GetRandomSurfacePoint();

				if (point.y >= allowedMinY && point.y <= allowedMaxY)
					points[count++] = point;
			}

			if (attempts >= maxAttempts)
				Debug.LogWarning($"Max attempts ({maxAttempts}) reached while generating random points. Some points may be missing.");

			if (count < n)
				System.Array.Resize(ref points, count);

			return points;
		}

		public static Vector3[] GetRandomPointsOnSurface(this Collider col, int n, BoundingShape safeZone = null, int maxAttempts = 10000) {
			if (col == null || n <= 0) {
				Debug.LogWarning("Invalid arguments passed to GetRandomPointsOnSurface.");
				return new Vector3[0];
			}

			var points = new Vector3[n];
			var count = 0;
			var attempts = 0;

			while (count < n && attempts < maxAttempts) {
				attempts++;

				var point = col.GetRandomSurfacePoint();

				if (safeZone == null || safeZone.ContainsPoint(point))
					points[count++] = point;
			}

			if (attempts >= maxAttempts)
				Debug.LogWarning($"Max attempts ({maxAttempts}) reached while generating random points. Some points may be missing.");

			if (count < n)
				System.Array.Resize(ref points, count);

			return points;
		}

		public static Vector3 GetRandomSurfacePoint(this Collider col) {
			switch (col) {
				case SphereCollider sphere:
					return sphere.GetRandomSurfacePoint();
				case BoxCollider box:
					return box.GetRandomSurfacePoint();
				case CapsuleCollider capsule:
					return capsule.GetRandomSurfacePoint();
				case MeshCollider mesh:
					return mesh.GetRandomSurfacePoint();
				default:
					Debug.LogWarning($"Collider type {col.GetType().Name} not supported.");
					return Vector3.zero;
			}
		}

		public static Vector3 GetRandomSurfacePoint(this SphereCollider sphere) {
			Vector3 dir = Random.onUnitSphere;
			float radius = sphere.radius * Mathf.Max(
				sphere.transform.lossyScale.x,
				Mathf.Max(sphere.transform.lossyScale.y, sphere.transform.lossyScale.z)
			);

			return sphere.transform.TransformPoint(sphere.center + dir * radius);
		}

		public static Vector3 GetRandomSurfacePoint(this BoxCollider box) {
			var local = new Vector3(
				Random.Range(-0.5f, 0.5f),
				Random.Range(-0.5f, 0.5f),
				Random.Range(-0.5f, 0.5f)
			);

			// Choose one axis to be on the surface
			var axis = Random.Range(0, 3);
			local[axis] = Random.value > 0.5f ? 0.5f : -0.5f;

			var scaled = Vector3.Scale(local, box.size);
			return box.transform.TransformPoint(box.center + scaled);
		}

		public static Vector3 GetRandomSurfacePoint(this CapsuleCollider capsule) {
			var height = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
			var radius = capsule.radius;

			if (Random.value < 0.5f) {
				// Cylindrical part
				var dir = Random.onUnitSphere;
				dir.y = 0;
				dir.Normalize();

				var y = Random.Range(-height, height);
				var local = new Vector3(dir.x * radius, y, dir.z * radius);
				return capsule.transform.TransformPoint(local + capsule.center);
			}
			else {
				// Top or bottom sphere cap
				var top = Random.value > 0.5f;
				var dir = Random.onUnitSphere;
				var yOffset = top ? height : -height;
				var local = new Vector3(dir.x * radius, yOffset + dir.y * radius, dir.z * radius);
				return capsule.transform.TransformPoint(local + capsule.center);
			}
		}

		public static Vector3 GetRandomSurfacePoint(this MeshCollider meshCollider) {
			Mesh mesh = meshCollider.sharedMesh;
			if (mesh == null) {
				Debug.LogWarning("MeshCollider has no mesh assigned.");
				return meshCollider.transform.position;
			}

			int[] triangles = mesh.triangles;
			Vector3[] vertices = mesh.vertices;

			int triIndex = Random.Range(0, triangles.Length / 3) * 3;
			Vector3 v0 = vertices[triangles[triIndex]];
			Vector3 v1 = vertices[triangles[triIndex + 1]];
			Vector3 v2 = vertices[triangles[triIndex + 2]];

			// Random barycentric coordinates
			float r1 = Mathf.Sqrt(Random.value);
			float r2 = Random.value;

			Vector3 point = (1 - r1) * v0 + (r1 * (1 - r2)) * v1 + (r1 * r2) * v2;
			return meshCollider.transform.TransformPoint(point);
		}

		#endregion
	}
}