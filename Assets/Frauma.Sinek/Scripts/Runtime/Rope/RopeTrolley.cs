using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="RopeTrolley"]/*'/>
	[RequireComponent(typeof(Rigidbody))]
	public class RopeTrolley : MonoBehaviour {

		[SerializeField] private SplineManager rail;
		[Tooltip("The rope hanging from this trolley. Its pull along the rail is what moves the trolley.")]
		[SerializeField] private PhysicsRope rope;
		[Tooltip("Pull along the rail, in newtons, needed to move the trolley.")]
		[SerializeField, Min(0.01f)] private float pullThreshold = 30f;
		[Tooltip("Metres moved per pull. 0 moves continuously for as long as the pull holds.")]
		[SerializeField, Min(0f)] private float stepDistance = 0.25f;
		[Tooltip("Metres per second along the rail.")]
		[SerializeField, Min(0.01f)] private float speed = 0.5f;

		private Rigidbody rb;
		// Normalized rail positions, left unwrapped on a closed rail.
		private float position, target;
		private Vector3 offset;
		private Quaternion rotation, placedFrame;

		void Awake() {
			rb = GetComponent<Rigidbody>();
			rb.isKinematic = true;
		}

		void Start() {
			position = target = rail.GetNearestPositionInSpline(rb.position);
			offset = rb.position - rail.EvaluatePosition(position);
			rotation = rb.rotation;
			placedFrame = Quaternion.Inverse(Frame(position));
		}

		void FixedUpdate() {
			if (position == target) {
				var pull = Vector3.Dot(rope.StartPull, Direction(rail.NormalizeSplinePosition(position)));
				if (Mathf.Abs(pull) < pullThreshold) return;

				var step = stepDistance > 0f ? stepDistance : speed * Time.fixedDeltaTime;
				target = position + Mathf.Sign(pull) * step / rail.SplineLength;
				if (!rail.IsClosed) {
					target = Mathf.Clamp01(target);
				}
			}

			position = Mathf.MoveTowards(position, target, speed * Time.fixedDeltaTime / rail.SplineLength);

			var t = rail.NormalizeSplinePosition(position);
			var turn = Frame(t) * placedFrame;
			rb.MovePosition(rail.EvaluatePosition(t) + turn * offset);
			rb.MoveRotation(turn * rotation);
		}

		private Quaternion Frame(float t) => Quaternion.LookRotation(Direction(t), Vector3.up);

		private Vector3 Direction(float t) {
			const float e = 0.001f;
			return (rail.EvaluatePosition(Mathf.Min(t + e, 1f)) - rail.EvaluatePosition(Mathf.Max(t - e, 0f))).normalized;
		}
	}
}
