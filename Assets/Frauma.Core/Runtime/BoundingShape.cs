using UnityEngine;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="BoundingShape"]/*'/>
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public class BoundingShape : MonoBehaviour {
		public enum ShapeType { Box, Sphere }

		public ShapeType shape = ShapeType.Box;
		public Vector3 center = Vector3.zero;
		public Vector3 size = Vector3.one;
		public float radius = 1f;

		public Vector3 WorldCenter => cachedTransform.position + cachedTransform.rotation * center;
		public Quaternion WorldRotation => cachedTransform.rotation;
		public Vector3 WorldScale => cachedTransform.lossyScale;

		private Transform cachedTransform;

		private Vector3 worldCenter;
		private Quaternion inverseRotation;
		private Vector3 halfExtents;
		private float sqrRadius;
		private int cachedFrame = -1;

		void Awake () {
			cachedTransform = transform;
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="BoundingShape.Refresh"]/*'/>
		public void Refresh() {
			if (cachedTransform == null)
				cachedTransform = transform;

			Vector3 scale = cachedTransform.lossyScale;
			Quaternion rot = cachedTransform.rotation;

			worldCenter = cachedTransform.position + rot * center;
			inverseRotation = new Quaternion(-rot.x, -rot.y, -rot.z, rot.w);

			halfExtents = new Vector3(
				Mathf.Abs(size.x * scale.x) * 0.5f,
				Mathf.Abs(size.y * scale.y) * 0.5f,
				Mathf.Abs(size.z * scale.z) * 0.5f
			);

			float scaledRadius = radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
			sqrRadius = scaledRadius * scaledRadius;

			cachedFrame = Time.frameCount;
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="BoundingShape.ContainsPoint"]/*'/>
		public bool ContainsPoint(Vector3 worldPoint) {
			if (cachedFrame != Time.frameCount)
				Refresh();

			if (shape == ShapeType.Sphere)
				return (worldPoint - worldCenter).sqrMagnitude <= sqrRadius;

			Vector3 pLocal = inverseRotation * (worldPoint - worldCenter);

			return Mathf.Abs(pLocal.x) <= halfExtents.x
				&& Mathf.Abs(pLocal.y) <= halfExtents.y
				&& Mathf.Abs(pLocal.z) <= halfExtents.z;
		}
	}
}
