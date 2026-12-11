using UnityEngine;
using Frauma.Core;

namespace Frauma.Sinek {
	public abstract class UIBaseState : IState {
		protected readonly UIManager manager;

		protected UIBaseState(UIManager manager) {
			this.manager = manager;
		}

		protected void HideUI() {
			manager.settingsMenu.SetActive(false);
			manager.pauseMenu.SetActive(false);
			manager.mainMenu.SetActive(false);
			manager.endScreen.SetActive(false);
		}

		protected void HideUIExcept(GameObject uiElement) {
			HideUI();
			uiElement.SetActive(true);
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