using UnityEngine;
using UnityEngine.UI;
using PrimeTween;

namespace Frauma.Sinek {
	[System.Serializable]
	public class UIHint {

		public Transform hint;
		public HintSettings settings;

		private MaskableGraphic[] fadeTargets;

		public void Initialize() {
			fadeTargets = hint.GetComponentsInChildren<MaskableGraphic>();
			ChangeHintAlpha(0f);
		}

		public void UpdatePosition(InteractiveAffector affector) {
			if (affector.flyWatchlist.Length == 0) return;
			
			var hintPos = affector.HintPosition;
			hint.position = Camera.main.WorldToScreenPoint(hintPos);
		}

		public void ChangeHintAlpha(float a) {
			foreach (var item in fadeTargets) {
				var tempCol = item.color;
				tempCol.a = Mathf.Lerp(0f, 1f, a);
				item.color = tempCol;
			}
		}

		public void Show() {
			foreach (var gfx in fadeTargets) {
				Tween.Color(gfx, gfx.color, settings.defaultColor, settings.fadeTime, Ease.OutSine);
			}
		}

		public void Hide() {
			var transparentCol = settings.defaultColor;
			transparentCol.a = 0f;
			foreach (var gfx in fadeTargets) {
				Tween.Color(gfx, settings.defaultColor, transparentCol, settings.fadeTime, Ease.OutSine);
			}
		}

		public void Flash() {
			foreach (var gfx in fadeTargets) {
				Tween.Color(gfx, settings.flashColor, settings.defaultColor, settings.flashTime, Ease.OutSine);
			}
		}
	}
}