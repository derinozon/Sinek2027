using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Collections;
using System.Threading.Tasks;

namespace Frauma.UI {
	public static class LerpHelper {

		public static async void LerpPosition(this Transform target, Vector3 endPosition, float duration) {
			float elapsedTime = 0;
			Vector3 startPossition = target.localPosition;

			while (elapsedTime < duration) {
				elapsedTime += Time.unscaledDeltaTime;
				target.localPosition = Vector3.Lerp(startPossition, endPosition, elapsedTime / duration);

				await Task.Yield();
			}

			//Makes sure possition is correct after animation
			target.localPosition = endPosition;

			await Task.Yield();
		}

		public static async void LerpPositionX(this Transform target, float endPosition, float duration) {
			float elapsedTime = 0;
			float startPossitionX = target.localPosition.x;

			while (elapsedTime < duration) {
				elapsedTime += Time.unscaledDeltaTime;
				target.localPosition = new Vector3(Mathf.Lerp(startPossitionX, endPosition, elapsedTime / duration),
					target.localPosition.y);

				await Task.Yield();
			}

			//Makes sure possition is correct after animation
			target.localPosition = new Vector3(endPosition,
					target.localPosition.y);

			await Task.Yield();
		}

		public static async void LerpPositionY(this Transform target, float endPosition, float duration) {
			float elapsedTime = 0;
			float startPossitionY = target.localPosition.y;

			while (elapsedTime < duration) {
				elapsedTime += Time.deltaTime;
				target.localPosition = new Vector3(target.localPosition.x,
				Mathf.Lerp(startPossitionY, endPosition, elapsedTime / duration));

				await Task.Yield();
			}

			//Makes sure possition is correct after animation
			target.localPosition = new Vector3(target.localPosition.x, endPosition);

			await Task.Yield();
		}
	}

	public class ToggleSlide : MonoBehaviour, IPointerDownHandler {
		#region Properties
		public bool IsActive { get { return _isActive; } set { _isActive = value; } }
		public float AnimationDuration { get { return _duration; } set { _duration = value; } }
		#endregion

		[SerializeField] private RectTransform _toggle;

		[Header("Settings")]
		[SerializeField] private bool _isActive;
		[SerializeField] private bool _snap = false;

		[Header("Position settings")]
		[SerializeField] private float _activPosition;
		[SerializeField] private float _deactivatedPossition;

		[Header("Optional UI")]
		[SerializeField] private Sprite _activeSprite = null;
		[SerializeField] private Sprite _inactiveSprite = null;

		[Header("Color Fade (Former UIToggle)")]
		[SerializeField] private Image targetImage;
		[SerializeField] private Color enabledColor;
		[SerializeField] private Color disabledColor;
		[SerializeField] private AnimationCurve animationCurve = AnimationCurve.Linear(0, 0, 1, 1);
		[SerializeField] private float fadeTime = 0.2f;

		[Space(10)]
		public ToggleEvent OnValueChange;

		private float _duration = 0.2f;

		private Image _knobImage;
		private Sprite _defaultKnobSprite;

		private void Awake() {
			_knobImage = _toggle.GetComponent<Image>();
			_defaultKnobSprite = _knobImage.sprite;
		}

		private void Start() {
			SetStartState();
		}

		/// <summary>
		/// Sets starting state
		/// </summary>
		private void SetStartState() {
			RefreshAndAnimate();
			SetSelectionSprites();
			UpdateColor(_isActive);
		}

		/// <summary>
		/// Sets optional selection sprites
		/// </summary>
		private void SetSelectionSprites() {
			if (IsActive) {
				_knobImage.sprite = _activeSprite != null ? _activeSprite : _defaultKnobSprite;
			}
			else {
				_knobImage.sprite = _inactiveSprite != null ? _inactiveSprite : _defaultKnobSprite;
			}
		}

		/// <summary>
		/// Handles toggle logic
		/// </summary>
		public void AnimateToggle() {
			if (IsActive) {
				LerpPosition(_toggle, _activPosition, _snap ? 0 : _duration);
			}
			else {
				LerpPosition(_toggle, _deactivatedPossition, _snap ? 0 : _duration);
			}

			IsActive = !IsActive;

			SetSelectionSprites();
			UpdateColor(IsActive);

			OnValueChange?.Invoke(IsActive);
		}

		/// <summary>
		/// Refresh UI without invoking event
		/// </summary>
		public void RefreshAndAnimate() {
			if (IsActive)
				LerpPosition(_toggle, _deactivatedPossition, _snap ? 0 : _duration);
			else
				LerpPosition(_toggle, _activPosition, _snap ? 0 : _duration);

			SetSelectionSprites();
			UpdateColor(IsActive);
		}

		public void OnPointerDown(PointerEventData eventData) {
			AnimateToggle();
		}

		/// <summary>
		/// Moves toggle knob
		/// </summary>
		private void LerpPosition(Transform target, float endPosition, float duration) {
			target.LerpPositionX(endPosition, duration);
		}

		/// <summary>
		/// Starts color fade
		/// </summary>
		private void UpdateColor(bool active) {
			if (targetImage == null)
				return;

			StopAllCoroutines();
			StartCoroutine(FadeColor(active));
		}

		/// <summary>
		/// Color fade coroutine
		/// </summary>
		private IEnumerator FadeColor(bool active) {
			Color startColor = targetImage.color;
			// For some reason gotta reverse
			// Color endColor = active ? enabledColor : disabledColor;
			Color endColor = !active ? enabledColor : disabledColor;

			float t = 0f;

			while (t < fadeTime) {
				float normalized = t / fadeTime;
				float curveValue = animationCurve.Evaluate(normalized);

				targetImage.color = Color.Lerp(startColor, endColor, curveValue);

				t += Time.unscaledDeltaTime;
				yield return null;
			}

			targetImage.color = endColor;
		}
	}

	[System.Serializable]
	public class ToggleEvent : UnityEvent<bool> { }
}