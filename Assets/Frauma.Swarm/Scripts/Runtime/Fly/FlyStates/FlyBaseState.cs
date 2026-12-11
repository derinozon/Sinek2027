using UnityEngine;
using Frauma.Core;

namespace Frauma.Swarm {
	public abstract class FlyBaseState : IState {
		protected readonly Fly fly;

		protected FlyBaseState(Fly fly) {
			this.fly = fly;
		}

		public virtual void OnEnter() {
			// noop
		}

		public virtual void Update() {
			// noop
		}

		public virtual void LateUpdate() {
			// noop
		}

		public virtual void FixedUpdate() {
			// noop
		}

		public virtual void OnCollisionEnter(Collision other) {
			// noop
		}

		public virtual void OnExit() {
			// noop
		}
	}
}