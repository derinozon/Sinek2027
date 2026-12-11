using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frauma.Swarm {

	public enum FlyRenderMode {
		[InspectorName("No Instancing")] None,
		[InspectorName("Instance Strokes")] Strokes,
		[InspectorName("Instance All")] All
	}

	/// <include file='Docs/docs.xml' path='docs/member[@name="FlyRenderer"]/*'/>
	[System.Serializable]
	public class FlyRenderer {

		public FlyRenderMode mode = FlyRenderMode.None;

		[Header("Base Model")]
		[SerializeField] private Mesh baseMesh;
		[SerializeField] private Material baseMaterial;
		[SerializeField] private float baseScale = 1f;

		[Header("Brush Strokes")]
		[SerializeField] private Mesh[] strokeMeshes;
		[SerializeField] private Material strokeMaterial;
		[SerializeField] private float strokeScale = 1f;
		[Range(0.1f, 1f)]
		[SerializeField] private float frameChangeRate = 0.175f;

		// Graphics.RenderMeshInstanced accepts at most 1023 matrices per call.
		private const int BatchSize = 1023;

		private Matrix4x4[] matrices;
		private Matrix4x4[] shadowMatrices;
		private int count = -1;
		private int currentStroke;
		private float animTimer;
		private bool warned;

		public void Render(IReadOnlyList<Fly> flies) {
			if (mode == FlyRenderMode.None || flies == null || flies.Count == 0) return;

			bool hasStrokes = strokeMeshes != null && strokeMeshes.Length > 0 && strokeMaterial != null;
			bool hasBase = baseMesh != null && baseMaterial != null;

			if (!hasStrokes || (mode == FlyRenderMode.All && !hasBase)) {
				if (!warned) {
					Debug.LogWarning("[FlyRenderer] Instancing is on but the required meshes/materials are unassigned.");
					warned = true;
				}
				return;
			}

			// The fly set only changes on spawn/add/kill/clear, so resize and strip then.
			if (count != flies.Count) {
				count = flies.Count;
				matrices = new Matrix4x4[count];
				StripFlyVisuals(flies);
			}

			AdvanceStroke();

			var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

			for (int i = 0; i < count; i++) {
				var t = flies[i].transform;
				var p = t.position;
				// The GFX child cancels the boid's rotation every frame, so flies render axis-aligned.
				matrices[i] = Matrix4x4.TRS(p, Quaternion.identity, t.lossyScale * strokeScale);
				min = Vector3.Min(min, p);
				max = Vector3.Max(max, p);
			}

			var bounds = new Bounds();
			bounds.SetMinMax(min, max);
			bounds.Expand(1f);

			DrawInstanced(strokeMaterial, strokeMeshes[currentStroke], bounds);

			if (mode == FlyRenderMode.All) {
				// Reuse the shared array with the base scale instead of allocating a second one.
				for (int i = 0; i < count; i++) {
					var t = flies[i].transform;
					matrices[i] = Matrix4x4.TRS(t.position, Quaternion.identity, t.lossyScale * baseScale);
				}
				DrawInstanced(baseMaterial, baseMesh, bounds);
			}
		}

		public void DrawShadows(CommandBuffer cmd, Material material, IReadOnlyList<Fly> flies) {
			if (baseMesh == null || flies == null) return;

			if (shadowMatrices == null) shadowMatrices = new Matrix4x4[BatchSize];

			for (int start = 0; start < flies.Count; start += BatchSize) {
				int n = Mathf.Min(BatchSize, flies.Count - start);
				for (int i = 0; i < n; i++) {
					var t = flies[start + i].transform;
					shadowMatrices[i] = Matrix4x4.TRS(t.position, Quaternion.identity, t.lossyScale * baseScale);
				}
				cmd.DrawMeshInstanced(baseMesh, 0, material, 0, shadowMatrices, n);
			}
		}

		// Picks one random stroke mesh for the whole swarm on a timer, mirroring FlyAnimator's
		// frame swap but shared across every fly instead of chosen per fly.
		private void AdvanceStroke() {
			animTimer += Time.deltaTime;
			if (animTimer < frameChangeRate) {
				if (currentStroke >= strokeMeshes.Length) currentStroke = 0;
				return;
			}
			animTimer = 0f;
			currentStroke = Random.Range(0, strokeMeshes.Length);
		}

		private void DrawInstanced(Material material, Mesh mesh, Bounds bounds) {
			if (mesh == null) return;

			var rp = new RenderParams(material) {
				worldBounds = bounds,
				shadowCastingMode = ShadowCastingMode.On,
				receiveShadows = true
			};

			for (int start = 0; start < count; start += BatchSize) {
				int n = Mathf.Min(BatchSize, count - start);
				Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, n, start);
			}
		}

		// GFX renders the fly base; its children render the brush strokes. Instance Strokes turns off
		// only the children (base stays a Unity MeshRenderer); Instance All turns off the whole GFX.
		// Runs only when the fly set changes.
		private void StripFlyVisuals(IReadOnlyList<Fly> flies) {
			for (int i = 0; i < flies.Count; i++) {
				var fly = flies[i];
				if (fly == null || fly.transform.childCount == 0) continue;

				var gfx = fly.transform.GetChild(0);

				if (mode == FlyRenderMode.All) {
					gfx.gameObject.SetActive(false);
				}
				else {
					for (int c = 0; c < gfx.childCount; c++) {
						gfx.GetChild(c).gameObject.SetActive(false);
					}
				}
			}
		}
	}
}
