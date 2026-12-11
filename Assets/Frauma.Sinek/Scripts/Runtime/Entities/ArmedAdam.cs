using UnityEngine;
using PrimeTween;

namespace Frauma.Sinek {
	public class ArmedAdam : MonoBehaviour {

		public Animator animator;
		public float walkSpeed = 1f;

		private bool canWalk;

		void Awake() {
			ShootingAndWalkingSequence();
		}

		void Update() {
			if (canWalk) {
				transform.Translate(transform.forward * walkSpeed * Time.deltaTime);
			}
		}

		private void ShootingAndWalkingSequence() {
			canWalk = true;
		}
	}
}
