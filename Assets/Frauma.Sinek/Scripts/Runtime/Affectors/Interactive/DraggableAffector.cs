using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {

	public class DraggableAffector : InteractiveAffector {

		public enum DragMode {
			SampleBased, Simple
		}

		public DragMode dragMode;
		public DraggableAffectorSettings dragSettings;
		public bool repositionTarget = true;

		protected Rigidbody rb;
		private FlyManager flyManager;
		private Transform oldFlyTarget;
		private Vector3 oldFlyTargetPos;
		private Transform tempPoints;
		private FlyController controller;

		#region MonoBehaviour

		protected override void Awake() {
			base.Awake();
			rb = GetComponentInChildren<Rigidbody>();
			OnAffectorActivate.AddListener(() => {
				if (flies.Count != 0) {
					flyManager = flies[0].ConnectedManager;

					if (dragMode == DragMode.SampleBased) {
						oldFlyTarget = controller.Target;
						oldFlyTargetPos = oldFlyTarget.position;
						var n = flyWatchlist.Length;
						var points = surfaceSampler.GetFlyLandingPoints(n);
						tempPoints = surfaceSampler.SpawnFlyTargets(points);
					}
				}
			});
			OnAffectorDeactivate.AddListener(() => {
				if (flyManager == null) return;
				
				if (dragMode == DragMode.SampleBased) {
					foreach (var fly in flyManager.Flies) {
						fly.target = oldFlyTarget;
					}
				}
				if (repositionTarget) {
					RepositionTarget();
				}
				flyManager = null;
				if (tempPoints != null) {
					Destroy(tempPoints.gameObject);
				}
			});
		}

		void Start() {
			controller = FlyController.Instance;
		}

		void FixedUpdate() {
			if (!flyManager || flies.Count == 0) return;

			if (dragMode == DragMode.SampleBased) {
				PullFromMultiplePositions();
			}
			else {
				ClassicPull(flyManager.settings.objectDragForce);
			}
		}

		protected override void OnDrawGizmosSelected() {
			base.OnDrawGizmosSelected();
		}

		#endregion

		#region Methods

		public void RepositionTarget() {
			// controller.MoveFlyTarget(hintSettings.hintPoint.position);
			controller.MoveFlyTarget(oldFlyTargetPos);
		}

		private void PullFromMultiplePositions() {
			for (int i = 0; i < flies.Count; i++) {
				var fly = flies[i];
				if (!fly.CheckState<LandedState>()) continue;

				var force = flyManager.Target.position - fly.Body.position;
				var forceUp = Vector3.Project(force, Vector3.up);
				force = Vector3.Lerp(force, forceUp, dragSettings.liftWeight);
				force = Vector3.ClampMagnitude(force, dragSettings.maxDragForceMagnitute);

				var forcePos = Vector3.Lerp(fly.Body.position, rb.worldCenterOfMass, dragSettings.objectDragPoint);
				rb.AddForceAtPosition(force * fly.Settings.objectDragForce * dragSettings.dragForceMultiplier * Time.fixedDeltaTime, forcePos);
				Debug.DrawLine(forcePos, forcePos + force, Color.blue);

				if (!rb.isKinematic)
					rb.angularVelocity = Vector3.ClampMagnitude(rb.angularVelocity, dragSettings.maxAngularSpeedOfAffector);
			}
		}

		// Todo: Make this private after removing legacy code
		public void ClassicPull(float objectDragForce) {
			var forceDir = (controller.Target.position - rb.position).normalized;
			rb.AddForce(objectDragForce * Time.fixedDeltaTime * forceDir);
		}

		// Legacy function, might be used later at some point
		private void AffectorRagdoll(Vector3 targetPosition, float objectDropForce) {
			var forceDir = (targetPosition - rb.position).normalized;
			rb.AddForce(0.01f * objectDropForce * forceDir, ForceMode.Impulse);
		}

		#endregion
	}
}