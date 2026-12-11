using UnityEngine;
using System.Collections;
using Unity.Cinemachine;

namespace Frauma.Sinek {
	public class RobotCleaner : SplineFollower {

		[Header("References")]
		public Collider headCol;
		public Transform headGfx, bodyGfx;
		public Transform rayOrigin;
		public Light visorLight;
		public AudioSource doorSlam;
		public AudioSource vacuumSound;
		public AudioSource rotateSound;
		public SplineMarker doorBlocker;

		[Header("Settings")]
		public float sensorDistance = 0.2f;
		public float rotationDuration = 0.5f;
		public float idleDuration = 0.4f;

		private bool isRotating = false;
		private float targetMoveSpeed;
		private bool goingReverse;
		private Rigidbody rb;
		private CinemachineImpulseSource impulseSource;
		private Transform decoy;
		private bool isCrushed;
		private int affectorMask;

		protected override void Awake() {
			base.Awake();
			targetMoveSpeed = moveSpeed;
			rb = GetComponent<Rigidbody>();
			impulseSource = GetComponent<CinemachineImpulseSource>();
			decoy = new GameObject("[TempRobotPos]").transform;
			affectorMask = LayerMask.GetMask("Affector");
		}

		void LateUpdate() {
			if (isRotating) return;

			var dir = goingReverse ? -transform.forward : transform.forward;
			var ray = new Ray(rayOrigin.position, dir);
			if (Physics.Raycast(ray, out RaycastHit hit, sensorDistance, affectorMask)) {
				StartCoroutine(RotateSmoothly(180f));
			}
		}

		void FixedUpdate() {
			rb.position = decoy.position;
			rb.rotation = decoy.rotation;
		}

		void OnCollisionEnter(Collision col) {
			if (col.gameObject.layer != LayerMask.NameToLayer("Affector"))
				return;

			if (col.gameObject.name == "Door" || col.gameObject.name == "ResidenceDoor") {
				var dist = Mathf.Abs(col.collider.bounds.min.y - headCol.bounds.max.y);

				if (dist <= 0.01f) {
					col.rigidbody.isKinematic = true;
					col.gameObject.isStatic = true;
					col.collider.gameObject.layer = LayerMask.NameToLayer("Fly");
					StopRobot();
				}
			}
		}

		protected override void Update() {
			if (isCrushed) return;
			HandleSplineMovement(decoy);
		}

		private void StopRobot() {
			StopAllCoroutines();
			rotateSound.Stop();

			StartCoroutine(LerpPitch());
			visorLight.color = Color.red;
			foreach (var rotator in GetComponentsInChildren<Rotator>()) {
				rotator.enabled = false;
			}

			// temp for exhibition
			doorSlam?.Play();
			impulseSource.GenerateImpulse();

			doorBlocker.enabled = false;
			isCrushed = true;

			gameObject.layer = LayerMask.NameToLayer("Robot");
		}

		private IEnumerator RotateSmoothly(float angle) {
			targetMoveSpeed *= -1f;
			moveSpeed = 0f;
			isRotating = true;

			Color originalColor = visorLight.color;
			visorLight.color = Color.red;
			rotateSound.Play();

			IEnumerator RotateOverTime(Transform target, float angleDeg, float duration) {
				Quaternion startRotation = target.rotation;
				Quaternion endRotation = startRotation * Quaternion.Euler(0, angleDeg, 0);

				float elapsed = 0f;

				while (elapsed < duration) {
					elapsed += Time.deltaTime;
					float t = elapsed / duration;

					target.rotation = Quaternion.Slerp(startRotation, endRotation, t);
					yield return null;
				}

				target.rotation = endRotation;
			}

			IEnumerator LerpColor(Light light, Color from, Color to, float duration) {
				float elapsed = 0f;

				while (elapsed < duration) {
					elapsed += Time.deltaTime;
					float t = elapsed / duration;

					light.color = Color.Lerp(from, to, t);
					yield return null;
				}

				light.color = to;
			}

			yield return RotateOverTime(headGfx, angle, rotationDuration);
			yield return RotateOverTime(bodyGfx, angle, rotationDuration);
			yield return LerpColor(visorLight, Color.red, originalColor, idleDuration);

			goingReverse = !goingReverse;
			isRotating = false;
			moveSpeed = targetMoveSpeed;
		}

		IEnumerator LerpPitch() {
				float elapsed = 0f;
				var duration = 1.4f;

				float startVolume = vacuumSound.volume;
				float startPitch = vacuumSound.pitch;

				while (elapsed < duration) {
					elapsed += Time.deltaTime;
					float t = elapsed / duration;

					vacuumSound.volume = Mathf.Lerp(startVolume, 0f, t);
					vacuumSound.pitch = Mathf.Lerp(startPitch, 0f, t);
					yield return null;
				}
			}

		void OnDrawGizmosSelected() {
			Gizmos.color = Color.red;
			Debug.DrawLine(headGfx.position, headGfx.position + headGfx.forward * sensorDistance);
		}
	}
}