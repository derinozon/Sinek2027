using UnityEngine;
using UnityEngine.Rendering.Universal;
using Frauma.Swarm;
using System.Collections.Generic;

namespace Frauma.Sinek {
	public class FlyBlobManager : MonoBehaviour {
		[System.Serializable]
		public class DecalData {
			public DecalProjector Projector;
			public Vector3 CurrentVelocity; // For SmoothDamp
			public float CurrentSizeVelocity;
			public float CurrentFadeVelocity;
		}

		public GameObject blobPrefab;

		[Header("Smoothness Settings")]
		public float positionSmoothing = 0.05f;
		public float rotationSpeed = 180f;
		public float lerpSpeed = 5f;

		[Header("Visual Range")]
		public float decalLenght = 2f;
		public float sourceInfluenceRadius = 15f;
		public float maxDecalSize = 1.2f;
		public float minDecalSize = 0.2f;

		private FlyManager flyManager;
		private FlyBlobSource[] blobSources; // Cached array of shadow casters
		private Dictionary<Fly, DecalData> flyDecalMap = new();

		#region Monobehaviour

		void Awake() {
			blobSources = FindObjectsByType<FlyBlobSource>();
		}

		void Start() {
			flyManager = FlyController.Instance ? FlyController.Instance.flyManager : FindAnyObjectByType<FlyManager>();
			SetupBlobs();

			if (flyManager != null) {
				flyManager.OnFliesChange += RefreshBlobs;
			}
		}

		void LateUpdate() {
			if (blobSources == null || blobSources.Length == 0) return;

			foreach (var item in flyDecalMap) {
				UpdateSingleBlob(item.Key, item.Value);
			}
		}

		#endregion

		#region Public Methods

		public void RenderDecals(bool val) {
			foreach (var kv in flyDecalMap) {
				kv.Value.Projector.enabled = val;
			}
		}

		#endregion

		#region Private Methods

		private void UpdateSingleBlob(Fly fly, DecalData data) {
			if (fly == null || data.Projector == null) return;

			// 1. State Check: If the fly is in the LandedState, hide the decal and exit early
			if (fly.CheckState<LandedState>()) {
				data.Projector.fadeFactor = Mathf.Lerp(data.Projector.fadeFactor, 0, Time.deltaTime * lerpSpeed);
				return;
			}

			Vector3 flyPos = fly.transform.position;
			Vector3 combinedDirection = Vector3.zero;
			float totalWeight = 0f;
			float totalDist = 0f;
			float minDistanceToSource = float.MaxValue;

			// 2. Proximity and Influence Calculation
			foreach (var source in blobSources) {
				if (source == null) continue;

				float dist = Vector3.Distance(flyPos, source.transform.position);

				// Keep track of the absolute closest source for the 0.3f cutoff
				if (dist < minDistanceToSource) {
					minDistanceToSource = dist;
				}

				if (dist < sourceInfluenceRadius) {
					float weight = 1f - (dist / sourceInfluenceRadius);
					Vector3 dirFromSource = (flyPos - source.transform.position).normalized;

					combinedDirection += dirFromSource * weight;
					totalDist += dist * weight;
					totalWeight += weight;
				}
			}

			// 3. Proximity Cutoff: If too close to any light source (0.3f), fade out
			// Also handles the fallback if no sources are in range
			if (minDistanceToSource < 0.6f || totalWeight <= 0) {
				data.Projector.fadeFactor = Mathf.Lerp(data.Projector.fadeFactor, 0, Time.deltaTime * lerpSpeed);
				return;
			}

			// 4. Calculate Targets
			Vector3 finalDir = (combinedDirection / totalWeight).normalized;
			float avgDist = totalDist / totalWeight;
			float targetFade = Mathf.Clamp01(1f - (avgDist / sourceInfluenceRadius));
			float targetSize = Mathf.Lerp(maxDecalSize, minDecalSize, avgDist / sourceInfluenceRadius);

			// 5. Apply Transformation
			Transform t = data.Projector.transform;
			t.position = Vector3.SmoothDamp(t.position, flyPos, ref data.CurrentVelocity, positionSmoothing);

			if (finalDir != Vector3.zero) {
				Quaternion targetRot = Quaternion.LookRotation(finalDir);
				t.rotation = Quaternion.RotateTowards(t.rotation, targetRot, rotationSpeed * Time.deltaTime);
			}

			// Update Decal specific properties
			data.Projector.size = new Vector3(
				Mathf.Lerp(data.Projector.size.x, targetSize, Time.deltaTime * lerpSpeed),
				Mathf.Lerp(data.Projector.size.y, targetSize, Time.deltaTime * lerpSpeed),
				data.Projector.size.z
			);

			data.Projector.fadeFactor = Mathf.Lerp(data.Projector.fadeFactor, targetFade, Time.deltaTime * lerpSpeed);
		}

		private void SetupBlobs() {
			if (flyManager == null) return;

			foreach (var fly in flyManager.Flies) {
				GameObject blobObj = Instantiate(blobPrefab, transform);
				if (blobObj.TryGetComponent(out DecalProjector projector)) {
					var tempSize = projector.size;
					tempSize.z = decalLenght;
					projector.size = tempSize;

					tempSize = projector.pivot;
					tempSize.z = decalLenght / 2f;
					projector.pivot = tempSize;
					flyDecalMap.Add(fly, new DecalData { Projector = projector });
				}
			}
		}

		private void RefreshBlobs() {
			foreach (var d in flyDecalMap.Values) {
				if (d.Projector) Destroy(d.Projector.gameObject);
			}
			flyDecalMap.Clear();
			SetupBlobs();
		}

		private void OnDestroy() {
			if (flyManager != null) {
				flyManager.OnFliesChange -= RefreshBlobs;
			}
		}

		#endregion
	}
}