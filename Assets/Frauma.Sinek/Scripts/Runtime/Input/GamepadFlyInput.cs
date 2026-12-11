using UnityEngine;

namespace Frauma.Sinek {
	public sealed class GamepadFlyInput : FlyInputDriver {

		private readonly FlyInputSettings.GamepadSettings settings;

		public GamepadFlyInput(FlyInputSettings.GamepadSettings settings) {
			this.settings = settings;
		}

		public override FlyInputSample Read(in FlyInputContext ctx) {
			var move = InputSystemManager.Instance.Move?.ReadValue<Vector2>() ?? Vector2.zero;

			if (move.sqrMagnitude <= settings.deadZone * settings.deadZone) {
				return FlyInputSample.None;
			}
			return new FlyInputSample(move);
		}
	}
}
