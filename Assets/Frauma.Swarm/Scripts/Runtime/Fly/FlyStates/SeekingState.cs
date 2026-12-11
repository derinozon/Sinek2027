namespace Frauma.Swarm {
	public class SeekingState : FlyBaseState {
		public SeekingState(Fly fly) : base(fly) { }

		public override void OnEnter() {
			fly.canMoveRandomly = false;
		}
	}
}
