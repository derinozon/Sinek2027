using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	[RequireComponent(typeof(Collider))]
	public class FlyGroup : FlyManager {

		public bool addFliesToMainOnTrigger = true;

		public void Init() {
			SpawnSwarm(null);
			FlyController.Instance.flyManager.AddFlies(flies);
			FlyController.Instance.flyManager.Target = target;
			Destroy(this);
		}

		void Update() {
			if (addFliesToMainOnTrigger)
				GetData(flies);
		}

		void OnTriggerEnter(Collider other) {
			if (!addFliesToMainOnTrigger) return;
			var fly = other.GetComponent<Fly>();
			if (fly) {
				if (fly.ConnectedManager != this) {

					var flyTarget = FlyController.Instance.flyManager.Target;
					foreach (var item in flies) {
						var rb = item.GetComponent<Rigidbody>();
						rb.linearVelocity = rb.angularVelocity = Vector3.zero;
						item.target = flyTarget;
					}

					fly.ConnectedManager.AddFlies(flies);
					// Have to set this false since Destroy takes until next frame
					addFliesToMainOnTrigger = false;
				}
			}
		}
	}
}