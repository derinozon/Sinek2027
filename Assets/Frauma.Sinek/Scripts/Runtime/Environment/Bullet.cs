using UnityEngine;
using PrimeTween;
using System;

namespace Frauma.Sinek {
	public class Bullet : MonoBehaviour {
		public float speed = 100f;
		private Action<Bullet> onCompleteCallback;
		private Light pointLight;

		void Awake() {
			pointLight = GetComponent<Light>();
		}

		public void Initialize(Vector3 startPoint, Vector3 hitPoint, Action<Bullet> completeCalllback) {
			transform.position = startPoint;
			transform.LookAt(hitPoint);
			onCompleteCallback = completeCalllback;

			float distance = Vector3.Distance(startPoint, hitPoint);
			float duration = distance / speed;

			Tween.Position(transform, endValue: hitPoint, duration: duration, ease: Ease.Linear)
				.OnComplete(() => {
					pointLight.enabled = false;
					onCompleteCallback?.Invoke(this);
				});
		}
	}
}