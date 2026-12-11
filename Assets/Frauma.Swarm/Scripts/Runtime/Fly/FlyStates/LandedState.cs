using UnityEngine;

namespace Frauma.Swarm {
	public class LandedState : FlyBaseState {
		public LandedState(Fly fly) : base(fly) { }

		private Rigidbody rb;
		private Rigidbody affectorBody;
		private FlyManager manager;
		private bool canTeleport = false;
		private Vector3 offset;
		// Target guard is a band aid solution
		private Transform targetGuard;

		public void FreezeBody() {
			rb.position = fly.target.position;
			rb.angularVelocity = rb.linearVelocity = Vector3.zero;
			rb.freezeRotation = true;
		}

		public override void OnEnter() {
			rb = fly.Body;
			manager = fly.ConnectedManager;
			affectorBody = manager.connectedAffector.GetComponent<Rigidbody>();
			targetGuard = fly.target;

			fly.canMoveRandomly = false;
			FreezeBody();

			if (fly.Settings.disableColliderOnDrag) {
				// fly.Collider.enabled = false;
				// fly.Collider.isTrigger = !false;
				fly.gameObject.layer = LayerMask.NameToLayer("FlyInteraction");
				offset = fly.target.position - rb.position;
				canTeleport = fly.Settings.disableColliderOnDrag;
			}
		}

		private void TeleportBody() {
			if (fly.target != targetGuard) {
				canTeleport = false;
			}
			if (canTeleport && affectorBody != null) {
				rb.position = fly.target.position + offset;
			}
		}

		public override void Update() {
			TeleportBody();
		}

		public override void FixedUpdate() {
			TeleportBody();
			// affectorBody.AddTorque(-affectorBody.angularVelocity * 0.5f, ForceMode.VelocityChange);
		}

		public override void OnExit() {
			affectorBody = null;
			canTeleport = false;
			fly.canMoveRandomly = true;
			rb.freezeRotation = false;

			if (fly.Settings.disableColliderOnDrag) {
				// fly.Collider.enabled = true;
				// fly.Collider.isTrigger = !true;
				fly.gameObject.layer = LayerMask.NameToLayer("Fly");
			}
			fly.EndLanding();
			// var joint = fly.gameObject.AddComponent<FixedJoint>();
		}
	}
}
