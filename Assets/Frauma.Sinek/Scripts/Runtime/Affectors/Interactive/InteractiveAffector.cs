using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class InteractiveAffector : FlyAffector {
		[Header("Surface Sampler")]
		public SurfaceSampler surfaceSampler;

		[System.Serializable]
		public struct HintSettings {
			public Transform hintPoint;
			public Vector3 hintOffset;
			public float hintAppearMultiplier;
			public float hintDisappearMultiplier;
		}

		[SerializeField] protected HintSettings hintSettings = new() {
			hintOffset = Vector3.zero,
			hintAppearMultiplier = 1f,
			hintDisappearMultiplier = 1.2f
		};

		public HintSettings GetHintSettings => hintSettings;
		public Vector3 HintPosition => hintSettings.hintPoint.position + hintSettings.hintOffset;

		protected override void Awake() {
			base.Awake();
			
			OnInsufficientFlies.AddListener(() => {
				UIManager.Instance?.hint.Flash();
			});
			OnFliesEnter.AddListener(() => {
				UIManager.Instance?.hint.Show();
			});
			OnFliesExit.AddListener(() => {
				UIManager.Instance?.hint.Hide();
			});
			OnAffectorActivate.AddListener(() => {
				UIManager.Instance?.hint.Hide();
			});
			OnAffectorDeactivate.AddListener(() => {
				UIManager.Instance?.hint.Show();
			});
		}

		public void DrawHintGizmos() {
			if (hintSettings.hintPoint == null) {
				hintSettings.hintPoint = transform;
			}
			Gizmos.color = Color.yellow;
			Gizmos.DrawWireSphere(HintPosition, 0.07f);
		}

		protected override void OnDrawGizmosSelected() {
			base.OnDrawGizmosSelected();
			DrawHintGizmos();
			surfaceSampler.RenderGizmos();
		}
	}
}