using System.Collections;
using UnityEngine;

namespace Frauma.Sinek {
	public class EndScreenState : UIBaseState {
		public EndScreenState(UIManager manager) : base(manager) { }

		public override void OnEnter() {
			HideUIExcept(manager.endScreen);
			
			manager.SetBlurPass(false);
			manager.ShowEndScreen();
		}

		public override void OnExit() {
			manager.endScreen.SetActive(false);
		}
	}
}