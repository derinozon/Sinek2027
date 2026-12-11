using UnityEngine;
using System.Collections.Generic;

namespace Frauma.Sinek {

	public class SwarmSurfaceGenerator : MonoBehaviour {

		public IReadOnlyList<Transform> GetAnchors => debugAnchors;

		[Header("Setup")]
		public SkinnedMeshRenderer targetSMR;
		private int flyCount;
		private List<Transform> debugAnchors = new List<Transform>();

		void Start() {
			GenerateSwarmTargets();
		}

		private void OnDrawGizmosSelected() {
			if (debugAnchors == null || debugAnchors.Count == 0) return;

			Gizmos.color = Color.yellow;
			foreach (Transform anchor in debugAnchors) {
				if (anchor != null) {
					// Draws a small solid sphere at each fly's target position
					Gizmos.DrawSphere(anchor.position, 0.02f);

					// Optional: Draw a thin line to the bone it's attached to
					Gizmos.color = new Color(1, 1, 0, 0.2f); // Transparent yellow
					Gizmos.DrawLine(anchor.position, anchor.parent.position);
					Gizmos.color = Color.yellow;
				}
			}
		}

		public IEnumerable<Transform> GenerateSwarmTargets() {
			var allFlies = FlyController.Instance.flyManager.Flies;
			flyCount = allFlies.Count;

			var tempMesh = new Mesh();
			targetSMR.BakeMesh(tempMesh);

			Vector3[] vertices = tempMesh.vertices;
			int[] triangles = tempMesh.triangles;
			Transform[] bones = targetSMR.bones;

			// 2. Prepare for Uniform Sampling (Area Weighted)
			float[] cumulativeAreas = new float[triangles.Length / 3];
			float totalArea = 0;

			for (int i = 0; i < triangles.Length; i += 3) {
				Vector3 v1 = vertices[triangles[i]];
				Vector3 v2 = vertices[triangles[i + 1]];
				Vector3 v3 = vertices[triangles[i + 2]];
				float area = Vector3.Cross(v2 - v1, v3 - v1).magnitude * 0.5f;
				totalArea += area;
				cumulativeAreas[i / 3] = totalArea;
			}

			// 3. Generate Points and Assign to Bones
			for (int i = 0; i < flyCount; i++) {
				if (i >= allFlies.Count) break;

				// Pick a random point on the mesh surface
				Vector3 localPos = GetRandomPointOnMesh(vertices, triangles, cumulativeAreas, totalArea);

				// Convert baked mesh local space to actual world space to find closest bone
				Vector3 worldPos = targetSMR.transform.TransformPoint(localPos);
				Transform closestBone = GetClosestBone(worldPos, bones);

				// Create a target anchor childed to the bone
				var anchor = new GameObject($"FlyTarget_{i}");
				anchor.transform.parent = closestBone;
				anchor.transform.position = worldPos;

				// 4. Assign to Fly
				// allFlies[i].target = anchor.transform;
				debugAnchors.Add(anchor.transform);
			}

			// Clean up the temporary mesh
			Destroy(tempMesh);
			return debugAnchors;
		}

		Vector3 GetRandomPointOnMesh(Vector3[] verts, int[] tris, float[] cumulativeAreas, float totalArea) {
			float randomWeight = Random.Range(0, totalArea);
			int triIndex = System.Array.BinarySearch(cumulativeAreas, randomWeight);
			if (triIndex < 0) triIndex = ~triIndex;

			int i = triIndex * 3;
			Vector3 a = verts[tris[i]];
			Vector3 b = verts[tris[i + 1]];
			Vector3 c = verts[tris[i + 2]];

			// Barycentric coordinate sampling
			float u = Random.value;
			float v = Random.value;
			if (u + v > 1) { u = 1 - u; v = 1 - v; }

			return a + u * (b - a) + v * (c - a);
		}

		Transform GetClosestBone(Vector3 worldPos, Transform[] bones) {
			Transform bestBone = bones[0];
			float closestDist = Mathf.Infinity;

			foreach (Transform bone in bones) {
				float dist = (bone.position - worldPos).sqrMagnitude;
				if (dist < closestDist) {
					closestDist = dist;
					bestBone = bone;
				}
			}
			return bestBone;
		}
	}
}