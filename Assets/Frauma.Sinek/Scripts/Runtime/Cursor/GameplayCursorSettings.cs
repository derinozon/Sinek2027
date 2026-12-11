using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Gameplay Cursor Settings", menuName = "Frauma/Sinek/Gameplay Cursor Settings", order = 0)]
	public class GameplayCursorSettings : ScriptableObject {
		[Range(0f, 1f)] public float cursorMaxAlpha = 0.522f;
		public float cursorFadeSpeed = 5f;
		[Range(0f, 1f)] public float cursorMaxScale = 0.4f;
		public float cursorScaleSpeed = 1.5f;
		public AnimationCurve cursorAnimation;
		public float sinAnimationSpeed = 8f;
		public float radius = 0.1f;
	}
}