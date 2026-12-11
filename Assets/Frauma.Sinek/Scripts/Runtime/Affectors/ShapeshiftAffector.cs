using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {

	public class ShapeshiftAffector : FlyAffector {

		[SerializeField] private SwarmSurfaceGenerator surfaceGenerator;
		private Transform oldFlyTarget;
		private Fly.FlyModifiers oldModifiers;
		private FlyController controller;

		protected override void Awake() {
			base.Awake();

			OnAffectorActivate.AddListener(StartShapeshift);
			OnAffectorDeactivate.AddListener(EndShapeshift);
		}

		void Start() {
			controller = FlyController.Instance;
		}

		private void StartShapeshift() {
			if (flies.Count != 0) {
				var anchors = surfaceGenerator.GetAnchors;
				var flies = controller.flyManager.Flies;

				oldModifiers = Fly.modifiers;
				oldFlyTarget = controller.Target;

				for (int i = 0; i < flies.Count; i++) {
					flies[i].target = anchors[i];
				}
				Fly.modifiers = modifierOverride;
			}
		}

		private void EndShapeshift() {
			foreach (var fly in controller.flyManager.Flies) {
				fly.target = oldFlyTarget;
				Fly.modifiers = oldModifiers;
			}
		}
	}
}