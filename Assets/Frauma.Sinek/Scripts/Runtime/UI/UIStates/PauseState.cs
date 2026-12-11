using UnityEngine;

namespace Frauma.Sinek {
	public class PauseState : UIBaseState {
		public PauseState(UIManager manager) : base(manager) { }

		public override void OnEnter() {
			HideUIExcept(manager.pauseMenu);
			
			manager.SetBlurPass(true);
			GameManager.Instance.OnPause?.Invoke(true);
			manager.eventSystem.SetSelectedGameObject(manager.pauseMenuFirstElement);
		}

		public override void Update() {
			if (InputSystemManager.Instance.WasUICancelPressedThisFrame()) {
				manager.shouldPause = false;
			}
		}

		public override void OnExit() {
			// We dont exit from the paused state for settings menu
		}
	}
}
