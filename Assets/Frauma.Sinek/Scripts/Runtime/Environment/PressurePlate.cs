using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Frauma {
	public class PressurePlate : MonoBehaviour {

		public Transform body;
		public UnityEvent OnPress;
		public UnityEvent OnRelease;
		public Vector3 pressOffset = Vector3.down * 0.4f;
		public float massLimit = 90;
		public float animationTime = 0.4f;
		public bool IsPressed => pressed;

		private Vector3 initialPos;
		private bool pressed;

		void Awake() {
			initialPos = body.position;
		}

		void OnTriggerEnter(Collider col) {
			Rigidbody rb = col.GetComponent<Rigidbody>();
			if (rb && rb.mass < massLimit) return;
			OnPress.Invoke();
			StopAllCoroutines();
			StartCoroutine(nameof(GoTowards), initialPos + pressOffset);
			pressed = true;
		}

		void OnTriggerExit(Collider col) {
			Rigidbody rb = col.GetComponent<Rigidbody>();
			if (rb && rb.mass < massLimit) return;
			OnRelease.Invoke();
			StopAllCoroutines();
			StartCoroutine(nameof(GoTowards), initialPos);
			pressed = false;
		}
		
		public IEnumerator GoTowards (Vector3 pos) {
			float elapsedTime = 0;
			Vector3 startingPos = body.position;

			while (elapsedTime < animationTime) {
				body.position = Vector3.Lerp(startingPos, pos, elapsedTime/animationTime);
				elapsedTime+=Time.deltaTime;
				yield return null;
			}
		}
	}
		
}