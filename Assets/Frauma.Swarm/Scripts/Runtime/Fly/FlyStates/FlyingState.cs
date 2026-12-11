namespace Frauma.Swarm {
	public class FlyingState : FlyBaseState {
		public FlyingState(Fly fly) : base(fly) { }

		public override void OnEnter() {
			fly.canMoveRandomly = true;
		}
	}
}
