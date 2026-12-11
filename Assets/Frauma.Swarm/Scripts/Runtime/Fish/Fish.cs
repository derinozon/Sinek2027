using UnityEngine;
using System.Collections;

namespace Frauma.Swarm {
	public class Fish : Boid {

		[Header("Kinematics")]
		public Transform targetJoint;

		private FishSettings settings;
		private Animator anim;

		void Awake() {
			cachedTransform = transform;
			rb = GetComponent<Rigidbody>();
			anim = GetComponentInChildren<Animator>();
			if (anim) {
				StartCoroutine("PeriodicEating");
			}
		}

		public void Initialize(FishSettings settings, Transform target) {
			this.target = target;
			this.settings = settings;
			InitializeBoid(settings);
		}

		public override void UpdateData() {
			acceleration = Vector3.zero;

			if (target != null) {
				Vector3 offsetToTarget = target.position - position;
				acceleration = SteerTowards(offsetToTarget, settings) * settings.targetWeight;
			}

			ComputeAccelerationFromRules(settings);
			Debug.DrawLine(cachedTransform.position, acceleration + cachedTransform.position, Color.magenta);

			if (IsHeadingForCollision()) {
				Vector3 collisionAvoidDir = ObstacleRays();
				Vector3 collisionAvoidForce = SteerTowards(collisionAvoidDir, settings) * settings.avoidCollisionWeight;
				Debug.DrawLine(cachedTransform.position, cachedTransform.position + collisionAvoidForce, Color.green);
				acceleration += collisionAvoidForce;
			}

			ComputeVelocityFromRules(settings);
			UpdatePositionField();
			ApplyVelocity(settings);

			CalculateRootKinematic();
			Debug.DrawLine(cachedTransform.position, acceleration + cachedTransform.position, Color.red);
		}

		private void CalculateRootKinematic() {
			float val = Mathf.Sin(Time.time * settings.animationSpeed * velocity.sqrMagnitude) * settings.rotationStrength;
			targetJoint.rotation = cachedTransform.rotation * Quaternion.Euler(0, val, 0);
		}

		private bool IsHeadingForCollision() {
			if (Physics.SphereCast(position, settings.boundsRadius, forward, out RaycastHit hit, settings.collisionAvoidDst, settings.obstacleMask)) {
				return true;
			}
			return false;
		}

		private Vector3 ObstacleRays() {
			Vector3[] rayDirections = BoidHelper.directions;

			for (int i = 0; i < rayDirections.Length; i++) {
				Vector3 dir = cachedTransform.TransformDirection(rayDirections[i]);
				Ray ray = new Ray(position, dir);
				if (!Physics.SphereCast(ray, settings.boundsRadius, settings.collisionAvoidDst, settings.obstacleMask)) {
					return dir;
				}
			}

			return forward;
		}

		private IEnumerator PeriodicEating() {
			anim.SetBool("Eat", true);
			yield return new WaitForSeconds(Random.Range(3, 6));
			anim.SetBool("Eat", false);
			StartCoroutine("PeriodicEating");
		}
	}
}