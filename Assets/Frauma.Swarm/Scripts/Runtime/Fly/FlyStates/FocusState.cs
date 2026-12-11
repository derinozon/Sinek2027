using UnityEngine;

namespace Frauma.Swarm {
	public class FocusState : FlyBaseState {

		private readonly PhysicsMaterial stickySurface = new("Sticky Surface") {
			dynamicFriction = 0f,
			staticFriction = 1f,
			frictionCombine = PhysicsMaterialCombine.Multiply,
			bounceCombine = PhysicsMaterialCombine.Minimum
		};

		public FocusState(Fly fly) : base(fly) { }

		public override void OnEnter() {
			fly.canMoveRandomly = false;
			fly.Collider.material = stickySurface;
		}

		public override void OnExit() {
			fly.canMoveRandomly = true;
			fly.Collider.material = null;
			fly.DisperseFlies();
		}
	}
}