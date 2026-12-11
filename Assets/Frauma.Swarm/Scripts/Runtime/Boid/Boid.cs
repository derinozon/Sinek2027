using UnityEngine;

namespace Frauma.Swarm {
	public class Boid : MonoBehaviour {

		public Transform target;
		protected Transform cachedTransform;
		protected Rigidbody rb;

		// State
		[HideInInspector] public Vector3 avgFlockHeading;
		[HideInInspector] public Vector3 avgAvoidanceHeading;
		[HideInInspector] public Vector3 centreOfFlockmates;
		[HideInInspector] public int numPerceivedFlockmates;
		[HideInInspector] public Vector3 position;
		[HideInInspector] public Vector3 forward;
		protected Vector3 velocity, acceleration;

		protected void InitializeBoid(SwarmSettings settings) {
			position = cachedTransform.position;
			forward = cachedTransform.forward;

			float startSpeed = (settings.minSpeed + settings.maxSpeed) / 2f;
			velocity = transform.forward * startSpeed;
		}

		public virtual void UpdateData() { }

		protected Vector3 SteerTowards(Vector3 vector, SwarmSettings settings) {
			Vector3 v = vector.normalized * settings.maxSpeed - velocity;
			return Vector3.ClampMagnitude(v, settings.maxSteerForce);
		}

		protected void ComputeVelocityFromRules(SwarmSettings settings) {
			velocity += acceleration * Time.deltaTime;
			var speed = velocity.magnitude;
			if (speed < 0.00001f) return;
			var dir = velocity / speed;
			speed = Mathf.Clamp(speed, settings.minSpeed, settings.maxSpeed);
			velocity = dir * speed;

			cachedTransform.forward = dir;
			forward = dir;
		}

		protected void ComputeAccelerationFromRules(SwarmSettings settings) {
			if (numPerceivedFlockmates != 0) {
				centreOfFlockmates /= numPerceivedFlockmates;

				Vector3 offsetToFlockmatesCentre = centreOfFlockmates - position;

				var alignmentForce = SteerTowards(avgFlockHeading, settings) * settings.alignWeight;
				var cohesionForce = SteerTowards(offsetToFlockmatesCentre, settings) * settings.cohesionWeight;
				var seperationForce = SteerTowards(avgAvoidanceHeading, settings) * settings.seperateWeight;

				acceleration += alignmentForce;
				acceleration += cohesionForce;
				acceleration += seperationForce;
			}
		}

		protected void UpdatePositionField() {
			position = rb ? rb.position : cachedTransform.position;
		}

		protected void ApplyVelocity(SwarmSettings settings) {
			if (rb) {
				rb.linearVelocity = velocity;
			}
			else {
				cachedTransform.position += velocity * Time.deltaTime;
			}
		}
	}
}