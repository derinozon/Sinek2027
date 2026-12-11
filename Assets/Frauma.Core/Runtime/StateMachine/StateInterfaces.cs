using UnityEngine;

namespace Frauma.Core {
	public interface IState {
		void OnEnter();
		void Update();
		void OnCollisionEnter(Collision other);
		void FixedUpdate();
		void LateUpdate();
		void OnExit();
	}

	public interface ITransition {
		IState To { get; }
		IPredicate Condition { get; }
	}

	public interface IPredicate {
		bool Evaluate();
	}
}