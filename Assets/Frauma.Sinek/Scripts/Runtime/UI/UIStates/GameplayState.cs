using UnityEngine;

namespace Frauma.Sinek {
	public class GameplayState : UIBaseState {
		public GameplayState(UIManager manager) : base(manager) { }

		public override void OnEnter() {
			HideUI();

			manager.SetBlurPass(false);
			GameManager.Instance.OnPause?.Invoke(false);
		}

		public override void Update() {
			if (InputSystemManager.Instance.WasUICancelPressedThisFrame()) {
				manager.shouldPause = true;
			}
		}

		public override void OnExit() {

		}
	}
}
