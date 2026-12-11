using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class DoorAffector : InteractiveAffector {
		[SerializeField] private float minDistanceToOpen = 0.4f;

		// Temp solution
		[SerializeField] private SplineMarker doorBlockerMarker;
		[SerializeField] private SplineMarker camMarker;
		[SerializeField] private SplineMarker releaseBlockerMarker;

		private Rigidbody rb;
		private Transform prevT;
		private FlyManager flyManager;

		protected override void Awake() {
			base.Awake();
			rb = GetComponentInChildren<Rigidbody>();
			rb.isKinematic = true;

			OnAffectorActivate.AddListener(() => {
				prevT = flyManager.Target;
				flyManager.Target = focusPoint;
			});
			OnAffectorDeactivate.AddListener(() => {
				flyManager.Target = prevT;
			});

			OnAffectorDeactivate.AddListener(() => {
				if (!rb.isKinematic) {
					camMarker.enabled = false;
					releaseBlockerMarker. enabled = false;
					this.enabled = false;
				}
			});
		}

		void Start () {
			flyManager = FlyController.Instance.flyManager;
		}

		void Update() {
			if (!affectorRunning || flies.Count == 0) return;

			if (rb.isKinematic)
				CheckDoorHandleDistance();
		}

		private void CheckDoorHandleDistance() {
			var center = flies[0].centreOfFlockmates;

			if ((center - focusPoint.position).magnitude < minDistanceToOpen) {
				rb.isKinematic = false;
				doorBlockerMarker.enabled = false;
				GetComponent<AudioSource>()?.Play();
			}
		}
	}
}