using Unity.Cinemachine;
using UnityEngine;

namespace Frauma.Sinek {
	public class GameplayCursor : MonoBehaviour {

		public float Radius => cursorSettings.radius;

		[Header("Cursor")]
		[SerializeField] private GameplayCursorSettings cursorSettings;
		[SerializeField] private bool spriteRendererPatch = true;
		
		[HideInInspector] public Vector3 movePos;
		[HideInInspector] public Vector3 lookPos;

		private Transform cursorT;
		private SpriteRenderer cursorGfx;
		private Material cursorMat;
		private Vector3 originalCursorScale;

		#region Monobehaviour

		void LateUpdate() {
			// Forced for bug fix, remove later
			// movePos = FlyController.Instance.Target.position;
			
			cursorT.position = movePos;
			cursorT.LookAt(lookPos);
		}

		void OnDrawGizmosSelected() {
			if (cursorSettings == null) return;

			Gizmos.color = Color.cyan;
			Gizmos.DrawWireSphere(transform.position, Radius);
		}

		#endregion
		
		#region Public Methods

		public void SetupCursor() {
			cursorT = transform;
			cursorGfx = cursorT.GetComponent<SpriteRenderer>();
			var tempColor = cursorGfx.color;
			tempColor.a = 0;
			cursorGfx.color = tempColor;
			originalCursorScale = cursorT.localScale;
			if (spriteRendererPatch) cursorMat = cursorGfx.material;
		}

		public void UpdateCursor(float time) {
			var progress = cursorSettings.cursorAnimation.Evaluate(time);

			// Cursor Fade
			var targetColor = cursorGfx.color;
			targetColor.a = progress * cursorSettings.cursorMaxAlpha;
			cursorGfx.color = Color.Lerp(cursorGfx.color, targetColor, Time.deltaTime * cursorSettings.cursorFadeSpeed);
			if (spriteRendererPatch) {
				cursorMat.SetColor("_Color", cursorGfx.color);
			}

			// Cursor scale
			var targetScale = originalCursorScale + Vector3.one * progress * cursorSettings.cursorMaxScale;
			cursorT.localScale = Vector3.Lerp(cursorT.localScale, targetScale, Time.deltaTime * cursorSettings.cursorScaleSpeed);
		}

		public void Wave () {
			var targetScale = originalCursorScale + Vector3.one * Mathf.Sin(Time.time * cursorSettings.sinAnimationSpeed) * cursorSettings.cursorMaxScale;
			cursorT.localScale = Vector3.Lerp(cursorT.localScale, targetScale, Time.deltaTime * cursorSettings.cursorScaleSpeed);
		}

		#endregion
	}
}