using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="MeshDeformer"]/*'/>
	public class MeshDeformer : MonoBehaviour {
		public enum Mode { Push, Pull }

		public BoundingShape shape;
		public MeshFilter[] targets;
		public Mode mode = Mode.Push;
		[Range(0f, 1f)] public float strength = 1f;
		public float pullDistance = 0.5f;
		public bool realtime;
		[SerializeField] private Mesh[] originalMeshes;

		private Mesh[] deformedMeshes;
		private readonly List<Vector3> vertices = new List<Vector3>();

		void Update() {
			if (realtime)
				Deform();
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="MeshDeformer.Deform"]/*'/>
		public void Deform() {
			if (shape == null || targets == null)
				return;

			if (originalMeshes == null || originalMeshes.Length != targets.Length)
				System.Array.Resize(ref originalMeshes, targets.Length);
			if (deformedMeshes == null || deformedMeshes.Length != targets.Length)
				System.Array.Resize(ref deformedMeshes, targets.Length);

			Transform shapeTransform = shape.transform;
			Vector3 scale = shapeTransform.lossyScale;
			Quaternion rotation = shapeTransform.rotation;
			Quaternion inverseRotation = Quaternion.Inverse(rotation);
			Vector3 worldCenter = shape.WorldCenter;
			Vector3 halfExtents = new Vector3(
				Mathf.Abs(shape.size.x * scale.x) * 0.5f,
				Mathf.Abs(shape.size.y * scale.y) * 0.5f,
				Mathf.Abs(shape.size.z * scale.z) * 0.5f
			);
			float radius = shape.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
			bool isBox = shape.shape == BoundingShape.ShapeType.Box;

			for (int i = 0; i < targets.Length; i++) {
				MeshFilter filter = targets[i];
				if (filter == null)
					continue;

				if (originalMeshes[i] == null)
					originalMeshes[i] = filter.sharedMesh;
				Mesh original = originalMeshes[i];
				if (original == null)
					continue;

				if (deformedMeshes[i] == null) {
					deformedMeshes[i] = Instantiate(original);
					deformedMeshes[i].name = original.name + " (Deformed)";
				}
				Mesh deformed = deformedMeshes[i];

				original.GetVertices(vertices);
				Matrix4x4 localToWorld = filter.transform.localToWorldMatrix;
				Matrix4x4 worldToLocal = filter.transform.worldToLocalMatrix;

				for (int j = 0; j < vertices.Count; j++) {
					Vector3 p = inverseRotation * (localToWorld.MultiplyPoint3x4(vertices[j]) - worldCenter);
					Vector3 surface;
					float weight;
					if (mode == Mode.Push)
						weight = isBox ? PushFromBox(p, halfExtents, out surface) : PushFromSphere(p, radius, out surface);
					else
						weight = isBox ? PullToBox(p, halfExtents, pullDistance, out surface) : PullToSphere(p, radius, pullDistance, out surface);

					if (weight > 0f)
						vertices[j] = worldToLocal.MultiplyPoint3x4(worldCenter + rotation * Vector3.Lerp(p, surface, weight * strength));
				}

				deformed.SetVertices(vertices);
				deformed.RecalculateBounds();
				filter.sharedMesh = deformed;
			}
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="MeshDeformer.Revert"]/*'/>
		public void Revert() {
			if (targets == null || originalMeshes == null)
				return;

			for (int i = 0; i < targets.Length && i < originalMeshes.Length; i++) {
				if (targets[i] != null && originalMeshes[i] != null)
					targets[i].sharedMesh = originalMeshes[i];
			}
		}

		static float PushFromBox(Vector3 p, Vector3 halfExtents, out Vector3 surface) {
			surface = p;
			float dx = halfExtents.x - Mathf.Abs(p.x);
			float dy = halfExtents.y - Mathf.Abs(p.y);
			float dz = halfExtents.z - Mathf.Abs(p.z);
			if (dx < 0f || dy < 0f || dz < 0f)
				return 0f;

			if (dx <= dy && dx <= dz)
				surface.x = Mathf.Sign(p.x) * halfExtents.x;
			else if (dy <= dz)
				surface.y = Mathf.Sign(p.y) * halfExtents.y;
			else
				surface.z = Mathf.Sign(p.z) * halfExtents.z;
			return 1f;
		}

		static float PushFromSphere(Vector3 p, float radius, out Vector3 surface) {
			surface = p;
			float sqrDistance = p.sqrMagnitude;
			if (sqrDistance >= radius * radius || sqrDistance == 0f)
				return 0f;

			surface = p * (radius / Mathf.Sqrt(sqrDistance));
			return 1f;
		}

		static float PullToBox(Vector3 p, Vector3 halfExtents, float pullDistance, out Vector3 surface) {
			surface = new Vector3(
				Mathf.Clamp(p.x, -halfExtents.x, halfExtents.x),
				Mathf.Clamp(p.y, -halfExtents.y, halfExtents.y),
				Mathf.Clamp(p.z, -halfExtents.z, halfExtents.z)
			);
			float distance = Vector3.Distance(p, surface);
			if (distance == 0f || distance >= pullDistance)
				return 0f;

			return 1f - distance / pullDistance;
		}

		static float PullToSphere(Vector3 p, float radius, float pullDistance, out Vector3 surface) {
			surface = p;
			float length = p.magnitude;
			float distance = length - radius;
			if (distance <= 0f || distance >= pullDistance)
				return 0f;

			surface = p * (radius / length);
			return 1f - distance / pullDistance;
		}
	}
}
