using System;
using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Fly Input Settings", menuName = "Frauma/Sinek/Fly Input Settings")]
	public class FlyInputSettings : ScriptableObject {

		[Serializable]
		public class GamepadSettings {
			[Tooltip("Stick magnitude below which input is ignored. Leave at 0 to defer to the action's own processors.")]
			[Range(0f, 0.5f)] public float deadZone = 0f;
		}

		[Serializable]
		public class MouseSettings {
			[Tooltip("Screen pixels the cursor travels per pixel of mouse motion.")]
			public float sensitivity = 1f;

			[Tooltip("Fraction of the screen the cursor is kept inside.")]
			[Range(0.5f, 1f)] public float cursorBounds = 0.98f;

			[Tooltip("Seconds of smoothing on the camera pose used for aiming. Rejects shake without lagging real camera moves. 0 disables it.")]
			public float shakeRejection = 0.12f;

			[Tooltip("Distance to the aim point that already produces full speed, in world units. Smaller eases in later and feels snappier.")]
			public float responseRange = 0.5f;

			[Tooltip("Distance that reads as arrived, so the swarm settles and the camera zooms back out.")]
			public float deadZone = 0.03f;
		}

		[Serializable]
		public class AutoSettings {
			[Tooltip("Mouse motion, in pixels this frame, that hands control to the mouse.")]
			public float pointerActivity = 1f;

			[Tooltip("Stick magnitude that hands control back to the gamepad. Checked first, so holding the stick is not interrupted by an idle mouse twitch.")]
			[Range(0.05f, 1f)] public float stickActivity = 0.2f;
		}

		public GamepadSettings gamepad = new();
		public MouseSettings mouse = new();
		public AutoSettings auto = new();
	}
}
