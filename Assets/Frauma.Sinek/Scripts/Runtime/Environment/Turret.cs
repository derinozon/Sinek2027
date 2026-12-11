using System.Collections;
using UnityEngine;
using PrimeTween;
using Frauma.Swarm;
using Unity.Cinemachine;
using UnityEngine.Events;
using Frauma.Core;

namespace Frauma.Sinek {

	public class Turret : MonoBehaviour {

		public bool canAim = true;
		public bool canShoot;
		public int ammoCount = 50;
		public float reloadTime = 0.1f;
		public float smoothing = 5f;
		public GameObject bullet;

		[Header("Vizor Settings")]
		public Transform vizor;
		public Vector3 vizorOffset = new(90f, 0f, 0f);
		private Quaternion vizorStartRot;

		[Header("Rotor Settings")]
		public Transform rotor;
		private Quaternion rotorStartRot;

		[Header("Barrel Settings")]
		public Transform barrel;
		public Transform barrelEnd;
		public Vector3 barrelOffset = new(90f, 0f, 0f);
		private Quaternion barrelStartRot;

		[Header("References")]
		[SerializeField] private LineRenderer lineRenderer;
		[SerializeField] private AudioSource audioSource;
		[SerializeField] private AudioClip shootClip;
		[SerializeField] private AudioClip emptyClip;
		[SerializeField] private CinemachineImpulseSource cameraBump;
		[SerializeField] private Animator animator;
		[SerializeField] private GameObject muzzleFlash;
		[SerializeField] private AudioSource airHiss;
		[SerializeField] private AudioClip turningSound;

		private SectorDoor sectorDoor;
		private SectorCamera sectorCamera;
		private BoundingShape bounds;
		private Transform target;
		private int flyLayer;
		private bool canSeekTarget = true;
		private bool canShutdown = true;
		private bool reloaded = true;
		private bool isOutOfAmmo = false;
		private float turretDistance = 250f;

		#region MonoBehaviour

		void Awake() {
			flyLayer = LayerMask.GetMask("Fly", "FlyInteraction");
			sectorDoor = FindAnyObjectByType<SectorDoor>();
			sectorCamera = FindAnyObjectByType<SectorCamera>();
			bounds = GetComponent<BoundingShape>();
		}

		void Start() {
			FindTarget();
		}

		void Update() {
			if (target == null) {
				lineRenderer.enabled = false;
				FindTarget();
				return;
			}

			if (rotor == null || barrel == null) return;

			TurretLogic();
		}

		#endregion

		#region Public Methods

		public void ActivateTurret() {
			var overlap = Physics.OverlapBox(transform.position + bounds.center, bounds.size * 0.5f, transform.rotation, ~LayerMask.NameToLayer("Affector"));
			if (overlap.Length > 0) {
				sectorCamera.TurnOff();
				sectorDoor.OpenDoor();
				return;
			}

			sectorCamera.Detect();
			animator.enabled = true;
			muzzleFlash.SetActive(false);
			lineRenderer.enabled = false;
			airHiss.Play();
			var animDuration = animator.GetCurrentAnimatorStateInfo(0).length;
			Tween.Delay(duration: animDuration, StartShooting);
			Tween.Delay(duration: animDuration - 0.8f, () => audioSource.PlayOneShot(turningSound));
		}

		#endregion

		#region Private Methods

		private void Reload() => reloaded = true;

		private void StartShooting() {
			animator.enabled = false;
			canAim = true;
			canShoot = true;

			vizorStartRot = vizor.rotation;
			rotorStartRot = rotor.rotation;
			barrelStartRot = barrel.rotation;
		}

		private void TurretLogic() {
			if (canAim) {
				RotateRotor();
				RotateBarrel();
				RotateVizor();
			}
			if (canShoot) {
				if (Physics.SphereCast(barrelEnd.position, 0.09f, barrelEnd.forward, out RaycastHit lazerHit, turretDistance)) {
					DrawLaser(lazerHit.point);
				}
				else {
					DrawLaser(-vizor.forward * turretDistance);
				}

				if (Physics.SphereCast(barrelEnd.position, 0.09f, barrelEnd.forward, out RaycastHit hit, turretDistance, flyLayer, QueryTriggerInteraction.Collide)) {
					if (hit.collider.TryGetComponent(out Fly fly)) {
						Shoot();
						return;
					}
				}
			}
		}

		private void Shoot() {
			if (ammoCount > 0) {
				if (reloaded) {
					if (Physics.SphereCast(barrelEnd.position, 0.09f, barrelEnd.forward, out RaycastHit hit, turretDistance)) {
						reloaded = false;
						ammoCount--;

						// Spawn Bullet
						Instantiate(bullet, barrelEnd.position, barrelEnd.rotation)
							.GetComponent<Bullet>()
							.Initialize(barrelEnd.position, hit.point, null);

						// Physical Effects
						var fly = hit.collider.GetComponent<Fly>();
						if (fly != null) {
							KillFly(fly);
						}
						else if (hit.rigidbody != null) {
							hit.rigidbody.AddForceAtPosition(barrelEnd.forward * 5f, hit.point, ForceMode.Impulse);
						}

						Tween.PositionZ(barrel, barrel.position.z - 0.1f, barrel.position.z, duration: 0.15f, ease: Ease.OutExpo);
						StartCoroutine(MuzzleFlash());

						cameraBump?.GenerateImpulse();

						if (audioSource && shootClip) audioSource.PlayOneShot(shootClip);

						Invoke(nameof(Reload), reloadTime);
					}
				}
			}
			else if (!isOutOfAmmo) {
				StartCoroutine(OutOfAmmo());
			}
		}

		private void DrawLaser(Vector3 targetPos) {
			if (lineRenderer == null) return;

			lineRenderer.enabled = true;
			lineRenderer.SetPosition(0, vizor.position);
			lineRenderer.SetPosition(1, targetPos);
		}

		private void KillFly(Fly fly) {
			var anim = fly.GetComponentInChildren<FlyAnimator>();
			Destroy(anim);
			FlyController.Instance.flyManager.KillFly(fly);

			target = null;
			
			if (FlyController.Instance.flyManager.Flies.Count == 0) {
				UIManager.Instance.FadeMaskable(UIManager.Instance.fader, 2.5f);
				Tween.Delay(2.5f, UIManager.Instance.Rewind);
				canShutdown = false;
			}
		}

		private IEnumerator OutOfAmmo() {
			isOutOfAmmo = true;
			for (int i = 0; i < 10; i++) {
				if (audioSource && emptyClip) audioSource.PlayOneShot(emptyClip);
				yield return new WaitForSeconds(reloadTime);
			}
			Shutdown();
		}

		private IEnumerator MuzzleFlash() {
			muzzleFlash.SetActive(true);
			muzzleFlash.transform.localScale = Random.Range(0.5f, 1f) * Vector3.one;
			muzzleFlash.transform.localEulerAngles = Random.Range(0f, 360f) * Vector3.forward;
			yield return new WaitForSeconds(0.015f);
			muzzleFlash.SetActive(false);
		}

		private void FindTarget() {
			if (!canSeekTarget) return;

			var flies = FlyController.Instance.flyManager.Flies;
			if (flies != null && flies.Count > 0) {
				target = flies[0].transform;
			}
			if (target == null) {
				Shutdown();
			}
		}

		private void Shutdown() {
			canAim = false;
			canShoot = false;
			canSeekTarget = false;

			if (!canShutdown) return;

			// Tween.Delay(duration: 0.45f, () => audioSource.PlayOneShot(turningSound));
			Tween.Rotation(vizor, vizorStartRot, 1f, Ease.InOutQuad);
			Tween.Rotation(rotor, rotorStartRot, 1f, Ease.InOutQuad);
			Tween.Rotation(barrel, barrelStartRot, 1f, Ease.InOutQuad).OnComplete(() => {
				audioSource.PlayOneShot(turningSound);
				airHiss.PlayDelayed(turningSound.length/3f);
				
				canShoot = false;
				canAim = false;
				lineRenderer.enabled = false;
				animator.enabled = true;
				animator.SetBool("ammoOut", true);
				var animDuration = animator.GetCurrentAnimatorStateInfo(0).length;
				Tween.Delay(duration: 0.1f, OpenDoor);
			});
		}

		private void OpenDoor() {
			sectorDoor.OpenDoor();
			sectorCamera.Normalize();
		}

		private void RotateRotor() {
			Vector3 direction = target.position - rotor.position;
			Vector3 horizontalDirection = new Vector3(direction.x, 0, direction.z);

			if (horizontalDirection != Vector3.zero) {
				Quaternion lookRotationY = Quaternion.LookRotation(horizontalDirection);
				rotor.rotation = Quaternion.Slerp(rotor.rotation, lookRotationY, Time.deltaTime * smoothing);
			}
		}

		private void RotateBarrel() {
			Vector3 barrelTargetDir = target.position - barrel.position;
			if (barrelTargetDir != Vector3.zero) {
				Quaternion lookRotationX = Quaternion.LookRotation(barrelTargetDir);
				Quaternion targetRotation = lookRotationX * Quaternion.Euler(barrelOffset);

				// float angle = targetRotation.eulerAngles.x;
				// if (angle > 180) angle -= 360f;

				// angle = Mathf.Clamp(angle, 0f, 135f);

				// Quaternion finalRot = Quaternion.Euler(angle, rotor.eulerAngles.y, 0f);
				barrel.rotation = Quaternion.Slerp(barrel.rotation, targetRotation, Time.deltaTime * smoothing);
			}
		}

		private void RotateVizor() {
			Vector3 vizorTargetDir = target.position - vizor.position;
			if (vizorTargetDir != Vector3.zero) {
				Quaternion lookRotationX = Quaternion.LookRotation(vizorTargetDir);
				Quaternion targetRotation = lookRotationX * Quaternion.Euler(vizorOffset);

				vizor.rotation = Quaternion.Slerp(vizor.rotation, targetRotation, Time.deltaTime * smoothing);
			}
		}

		#endregion
	}
}