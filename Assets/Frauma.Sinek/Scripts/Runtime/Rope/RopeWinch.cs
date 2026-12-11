using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="RopeWinch"]/*'/>
	public class RopeWinch : MonoBehaviour {

		[SerializeField] private PhysicsRope rope;
		[Tooltip("Metres reeled per second.")]
		[SerializeField, Min(0.01f)] private float speed = 0.5f;
		[SerializeField, Min(0f)] private float minLength = 0.5f;
		[SerializeField, Min(0f)] private float maxLength = 5f;

		[Header("Drum")]
		[Tooltip("Optional model spun as the rope winds on and off.")]
		[SerializeField] private Transform drum;
		[SerializeField] private Vector3 drumAxis = Vector3.right;
		[SerializeField, Min(0.001f)] private float drumRadius = 0.1f;

		// -1 reeling in, 1 paying out, 0 stopped.
		private float direction;

		public void ReelIn() => direction = -1f;

		public void ReelOut() => direction = 1f;

		public void Stop() => direction = 0f;

		void FixedUpdate() {
			if (direction == 0f) return;

			var before = rope.Length;
			var target = direction < 0f ? minLength : maxLength;
			var length = Mathf.MoveTowards(before, target, speed * Time.fixedDeltaTime);
			rope.Length = length;
			// Also stop when the rope refuses to go shorter than one link.
			if (length == target || rope.Length == before) {
				direction = 0f;
			}

			if (drum) {
				drum.Rotate(drumAxis, (before - rope.Length) / drumRadius * Mathf.Rad2Deg, Space.Self);
			}
		}
	}
}
