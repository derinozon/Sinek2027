using UnityEngine;
using System;
using Frauma.Swarm;
using Frauma.Core;
using System.Collections.Generic;
using UnityEngine.Events;
using Unity.Cinemachine;
// using UnityEditor.Events;

namespace Frauma.Sinek {
	public class VentAffector : DraggableAffector {

		public AnimationCurve deformationCurve;
		public float appliedForce;
		public float maxForceRequired = 1000;
		public float maxDistToTarget = 0.5f;

		public CameraManager camManager;

		public GameObject ventLookCamera;

		public GameObject cineMachineCamera;
		[SerializeField][Range(0f, 1f)] private float progress;
		public UnityEvent OnVentPop;

		public AudioSource popSfx;

		[SerializeField] private Rigidbody[] screwBodies;
		private bool shouldCheckProgress;
		private CinemachineImpulseSource impulseSource;
		private SkinnedMeshRenderer[] deformMeshes;
		private float prevAnimProgress;

		protected override void Awake() {
			base.Awake();

			OnAffectorActivate.AddListener(() => {
				shouldCheckProgress = true;
			});
			OnFliesEnter.AddListener(() => {
				camManager.ChangeCamera(ventLookCamera);
			});
			OnFliesExit.AddListener(() => {
				camManager.ChangeCamera(cineMachineCamera);
			});
			OnAffectorDeactivate.AddListener(() => {
				shouldCheckProgress = false;
				if (progress < 1f) {
					progress = 0f;
				}
			});
			OnVentPop.AddListener(() => {
				RepositionTarget();
				foreach (var screw in screwBodies) {
					screw.isKinematic = false;
					screw.AddForce(screw.transform.right * -100, ForceMode.Impulse);
				}
				OnFliesExit.Invoke();
				OnFliesEnter.RemoveAllListeners();
				OnFliesExit.RemoveAllListeners();
				OnFliesEnter.AddListener(() => {
					UIManager.Instance?.hint.Show();
				});
				OnFliesExit.AddListener(() => {
					UIManager.Instance?.hint.Hide();
				});
				OnVentPop.RemoveAllListeners();
			});
			deformMeshes = GetComponentsInChildren<SkinnedMeshRenderer>();
			impulseSource = GetComponent<CinemachineImpulseSource>();
		}

		void Update() {
			if (progress < 1f)
				ProgressVent();
		}

		private void ProgressVent() {
			if (!shouldCheckProgress) return;

			for (int i = 0; i < flies.Count; i++) {
				var fly = flies[i];
				if (!fly.CheckState<LandedState>()) continue;

				var targetPos = FlyController.Instance.Target.position;
				appliedForce += Vector3.Distance(fly.position, targetPos) * Time.deltaTime;
			}

			progress = appliedForce / maxForceRequired;
			if (progress >= 1f) {
				progress = 1f;
				rb.isKinematic = false;
				rb.linearVelocity = rb.angularVelocity = Vector3.zero;
				popSfx.pitch -= 0.15f;
				popSfx.Play();
				OnVentPop?.Invoke();
			}

			foreach (var mesh in deformMeshes) {
				var animProgress = deformationCurve.Evaluate(progress) * 100f;
				if (animProgress != prevAnimProgress) {
					impulseSource.GenerateImpulse(0.07f);
					popSfx.Play();
					popSfx.pitch -= 0.15f;
				}
				prevAnimProgress = animProgress;
				mesh.SetBlendShapeWeight(0, animProgress);
			}
		}

		void OnDrawGizmos() {
			Gizmos.color = Color.mediumSeaGreen;
			Debug.DrawLine(transform.position, transform.position + Vector3.forward * appliedForce, Color.mediumSeaGreen);
		}
	}
}