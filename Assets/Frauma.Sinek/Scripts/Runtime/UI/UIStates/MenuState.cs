namespace Frauma.Sinek {
	public class MenuState : UIBaseState {
		public MenuState(UIManager manager) : base(manager) { }

		public override void OnEnter() {
			HideUIExcept(manager.mainMenu);
			
			manager.SetBlurPass(false);
		}

		public override void OnExit() {
			manager.mainMenu.SetActive(false);
		}
	}
}
