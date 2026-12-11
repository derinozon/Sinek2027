using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	public class CutoutManager : MonoBehaviour {
		public enum CutoutMode {
			Global,
			Selective
		}

		private const string TARGET_SHADER = "Frauma/FraumaLit";
		private const int MAX_HITS = 32;

		[Header("Settings")]
		[SerializeField] private CutoutMode mode = CutoutMode.Selective;
		[SerializeField] private Transform targetObject;
		[SerializeField] private LayerMask wallMask;

		[Header("SphereCast Settings")]
		[SerializeField, Tooltip("The width of the vision 'tunnel'")]
		private float sphereRadius = 0.5f;

		[Header("Appearance")]
		[SerializeField, Range(0, 1)] private float cutoutSize = 0.1f;
		[SerializeField, Range(0, 1)] private float falloffSize = 0.05f;

		private Camera mainCamera;
		private List<Material> allShaderMaterials = new();
		private List<Material> activeCutoutMaterials = new();
		private Dictionary<MeshRenderer, Material[]> rendererMaterials = new();
		private RaycastHit[] hitBuffer = new RaycastHit[MAX_HITS];
		private Action<Material, Vector2> applyProperties;

		void Start() {
			mainCamera = Camera.main;
			applyProperties = ApplyShaderProperties;
			RefreshGlobalMaterialList();
		}

		void Update() {
			if (targetObject == null) return;

			ResetMaterials();

			Vector2 cutoutPos = mainCamera.WorldToViewportPoint(targetObject.position);
			// Calculate screen position, don't cast to float!
			cutoutPos.y /= (Screen.width / Screen.height);

			if (mode == CutoutMode.Global) {
				ApplyGlobalMode(cutoutPos);
			}
			else {
				foreach (var mat in allShaderMaterials) {
					mat.SetFloat("_ENABLE_CUTOUT", 0f);
				}
				ApplySelectiveMode(cutoutPos);
			}
		}

		private void ApplyGlobalMode(Vector2 cutoutPos) {
			foreach (var mat in allShaderMaterials) {
				if (mat == null) continue;
				ApplyShaderProperties(mat, cutoutPos);
				activeCutoutMaterials.Add(mat);
			}
		}

		private void ApplySelectiveMode(Vector2 cutoutPos) {
			Vector3 origin = mainCamera.transform.position;
			Vector3 direction = targetObject.position - origin;
			float distanceToTarget = direction.magnitude;

			int hitCount = Physics.SphereCastNonAlloc(origin, sphereRadius, direction.normalized, hitBuffer, distanceToTarget, wallMask);

			for (int i = 0; i < hitCount; i++) {
				var hit = hitBuffer[i];
				if (hit.distance >= distanceToTarget - 0.1f) continue;

				var cutoutObj = hit.transform.GetComponent<CutoutObject>();
				if (cutoutObj != null) {
					cutoutObj.Apply(cutoutPos, applyProperties);
				}
				else {
					var ren = hit.transform.GetComponent<MeshRenderer>();
					if (ren == null) continue;

					if (!rendererMaterials.TryGetValue(ren, out var mats)) {
						mats = ren.materials;
						rendererMaterials[ren] = mats;
					}

					foreach (var mat in mats) {
						ApplyShaderProperties(mat, cutoutPos);
						activeCutoutMaterials.Add(mat);
					}
				}
			}
		}

		private void ApplyShaderProperties(Material mat, Vector2 pos) {
			mat.SetFloat("_ENABLE_CUTOUT", 1f);
			mat.SetVector("_CutoutPos", pos);
			mat.SetFloat("_CutoutSize", cutoutSize);
			mat.SetFloat("_FalloffSize", falloffSize);
		}

		private void ResetMaterials() {
			foreach (var mat in activeCutoutMaterials) {
				if (mat != null) mat.SetFloat("_ENABLE_CUTOUT", 0f);
			}
			activeCutoutMaterials.Clear();
		}

		public void RefreshGlobalMaterialList() {
			allShaderMaterials.Clear();
			rendererMaterials.Clear();
			var allRenderers = FindObjectsByType<MeshRenderer>();
			foreach (var ren in allRenderers) {
				foreach (var mat in ren.sharedMaterials) {
					if (mat != null && mat.shader.name == TARGET_SHADER) {
						if (!allShaderMaterials.Contains(mat)) {
							allShaderMaterials.Add(mat);
							mat.SetFloat("_ENABLE_CUTOUT", 0f);
						}
					}
				}
			}
		}
	}
}