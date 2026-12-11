using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class DraggableDoor : DraggableAffector {

		[SerializeField] private SplineMarker camMarker;
		[SerializeField] private SplineMarker doorBlockerMarker;
		[SerializeField] private SplineMarker releaseBlockerMarker;
		
		private AudioSource unlockSfx;

		private bool firstTime = true;

		protected override void Awake() {
			base.Awake();

			unlockSfx = GetComponentInChildren<AudioSource>();
			rb.isKinematic = true;

			OnAffectorDeactivate.AddListener(() => {
				if (!rb.isKinematic) {
					camMarker.enabled = false;
					releaseBlockerMarker.enabled = false;
				}
			});
		}

		void Update() {
			if (rb.transform.eulerAngles.y > -15f) {
				camMarker.enabled = true;
			}

			if (affectorRunning && firstTime) {
				int landedCount = 0;
				for (int i = 0; i < flies.Count && landedCount < flyCountRequired; i++) {
					if (flies[i].CheckState<LandedState>()) {
						landedCount++;
					}
				}

				if (landedCount >= flyCountRequired) {
					rb.isKinematic = false;
					unlockSfx.Play();
					firstTime = false;
					doorBlockerMarker.enabled = false;
				}
			}
		}
	}
}