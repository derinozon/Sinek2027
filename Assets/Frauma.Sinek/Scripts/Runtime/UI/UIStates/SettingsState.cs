namespace Frauma.Sinek {
	public class SettingsState : UIBaseState {
		public SettingsState(UIManager manager) : base(manager) { }

		public override void OnEnter() {
			HideUIExcept(manager.settingsMenu);
			
			manager.SetBlurPass(true);
			manager.eventSystem.SetSelectedGameObject(manager.settingsFirstElement);
			manager.UpdateSettingsElementsValues();
		}

		public override void Update() {
			if (InputSystemManager.Instance.WasUICancelPressedThisFrame()) {
				manager.shouldShowSettings = false;
			}
		}

		public override void OnExit() {
			
		}
	}
}
