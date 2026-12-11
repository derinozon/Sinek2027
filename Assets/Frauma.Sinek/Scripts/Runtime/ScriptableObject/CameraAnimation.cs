using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Camera Animation", menuName = "Frauma/Sinek/Camera Animation")]
	public class CameraAnimation : ScriptableObject {

		[Header("Settings")]
		public float smoothing = 1.44f;
		public CameraAnimationClip[] clips;

		public enum FieldToAnimate {
			Tilt, Pan, ScreenPositionX, ScreenPositionY, ZoomScale
		}

		[System.Serializable]
		public struct CameraAnimationClip {
			public FieldToAnimate fieldToAnimate;
			public float multiplier;
			public AnimationCurve curve;
		}

		public void Animate(float pos) {
			var camMgr = CameraManager.Instance;
			if (camMgr == null) return;

			foreach (var anim in clips) {
				var val = anim.curve.Evaluate(pos) * anim.multiplier;

				float Apply(float current) => Mathf.Lerp(current, val, Time.deltaTime * smoothing);

				switch (anim.fieldToAnimate) {
					// Recomposer
					case FieldToAnimate.Tilt:
						camMgr.animTilt = Apply(camMgr.animTilt);
						break;

					case FieldToAnimate.Pan:
						camMgr.animPan = Apply(camMgr.animPan);
						break;

					case FieldToAnimate.ZoomScale:
						camMgr.animZoom = Apply(camMgr.animZoom);
						break;

					// Position Composer
					case FieldToAnimate.ScreenPositionX:
						camMgr.animScreenPosX = Apply(camMgr.animScreenPosX);
						break;

					case FieldToAnimate.ScreenPositionY:
						camMgr.animScreenPosY = Apply(camMgr.animScreenPosY);
						break;
				}
			}
		}
	}
}