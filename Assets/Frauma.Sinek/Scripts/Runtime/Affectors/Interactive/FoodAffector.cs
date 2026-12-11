using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class FoodAffector : InteractiveAffector {

		struct EatingData {
			public Fly fly;
			public Vector3 surfacePoint, airPoint;
			public Transform tempTarget;
		}

		public AudioSource audioSource;
		public float eatingSpeed = 0.6f;
		[Range(0f, 1f)]
		public float progress = 0f;
		[Header("Settings Overrides")]
		public float focusTargetModifier = 1.55f;
		public float randomForce = 36f;

		private FlyManager flyManager;
		private Transform oldFlyTarget;
		private Transform tempPoints;
		private FlyController controller;

		private EatingData[] data;
		private bool shouldProgressEating;
		private FlySettings originalSettings, modifiedSettings = null;

		protected override void Awake() {
			base.Awake();

			OnAffectorActivate.AddListener(() => {
				StartEating();
			});
			OnAffectorDeactivate.AddListener(() => {
				EndEating();
			});
		}

		void Start() {
			controller = FlyController.Instance;
		}

		void LateUpdate() {
			if (shouldProgressEating) {
				ProgressEating();
			}
		}

		void TriggerEnter(Collider col) {
			if (col == surfaceSampler.sampleCollider) {
				if (audioSource != null) {
					audioSource.PlayOneShot(audioSource.clip, audioSource.volume);
					progress += Time.deltaTime * eatingSpeed;
					if (progress >= 1f) {
						progress = 1f;
						OnAffectorDeactivate.Invoke();
						// gameObject.SetActive(false);
						this.enabled = false;
					}
				}
			}
		}

		void StartEating() {
			if (flies.Count != 0) {
				flyManager = flies[0].ConnectedManager;

				// Prepare modified settings if its the first time
				if (modifiedSettings == null) {
					originalSettings = flyManager.settings;
					modifiedSettings = Instantiate(originalSettings);
					modifiedSettings.focusTargetWeightMultiplier = focusTargetModifier;
					// Random movement not enabled during focus
					modifiedSettings.randomForce = randomForce;
					modifiedSettings.maxSpeed *= 0.5f;
				}

				foreach (var fly in flyWatchlist) {
					fly.Settings = modifiedSettings;
					fly.TriggerEnterEvent.AddListener(TriggerEnter);
				}

				oldFlyTarget = controller.Target;
				var n = flyWatchlist.Length;
				var points = surfaceSampler.GetFlyLandingPoints(n);
				tempPoints = surfaceSampler.SpawnFlyTargets(points);
			}

			FillEatingData();
			shouldProgressEating = true;
		}

		void EndEating() {
			if (flyManager == null) return;

			foreach (var fly in flyManager.Flies) {
				fly.Settings = originalSettings;
				fly.TriggerEnterEvent.RemoveListener(TriggerEnter);
				fly.target = oldFlyTarget;
			}
			Destroy(modifiedSettings);
			flyManager = null;
			if (tempPoints != null) {
				Destroy(tempPoints.gameObject);
			}

			data = null;
			shouldProgressEating = false;
		}

		void FillEatingData() {
			data = new EatingData[flies.Count];
			for (int i = 0; i < flies.Count; i++) {
				data[i].fly = flies[i];
				data[i].surfacePoint = flies[i].target.position;
				data[i].airPoint = ComputeAirPoint(flies[i]);
			}
		}

		Vector3 ComputeAirPoint(Fly fly) {
			var randAirPoint = new Vector3(
				Random.Range(0f, 0.2f),
				Random.Range(0.2f, 0.5f),
				Random.Range(0f, 0.2f)
			);
			return fly.target.position + randAirPoint;
		}

		private void ProgressEating() {

			// if (!shouldCheckProgress) return;

			// foreach (var fly in flies.Where(f => f.CheckState<LandedState>())) {
			// 	var targetPos = FlyController.Instance.Target.position;
			// 	appliedForce += Vector3.Distance(fly.position, targetPos) * Time.deltaTime;
			// }

			// progress = appliedForce / maxForceRequired;
			// if (progress >= 1f) {
			// 	progress = 1f;
			// 	rb.isKinematic = false;
			// 	rb.linearVelocity = rb.angularVelocity = Vector3.zero;
			// 	OnVentPop?.Invoke();
			// }

			// foreach (var mesh in deformMeshes) {
			// 	var animProgress = deformationCurve.Evaluate(progress) * 100f;
			// 	mesh.SetBlendShapeWeight(0, animProgress);
			// }
		}

		protected override void OnDrawGizmosSelected() {
			base.OnDrawGizmosSelected();
		}
	}
}


// For later when time is abundent
// private void ProgressEating() {

// 			for (int i = 0; i < data.Length; i++) {
// 				var fly = data[i].fly;
// 				var landed = fly.CheckState<LandedState>();

// 				if (landed) {
// 					fly.target.position = data[i].airPoint;
// 				}
// 				else {
// 					if (Vector3.Distance(data[i].fly.position, data[i].airPoint) < 0.2f) {
// 						data[i].fly.target.position = data[i].surfacePoint;
// 					}
// 				}
// 			}

// 		}