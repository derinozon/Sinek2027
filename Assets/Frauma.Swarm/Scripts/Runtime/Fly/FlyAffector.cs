using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using Frauma.Core;

namespace Frauma.Swarm {
	public class FlyAffector : MonoBehaviour {

		[Header("Affector Settings")]
		public Transform focusPoint;

		public Fly[] flyWatchlist;
		public BoundingShape Bounds => bounds;
		public float ActivationDistance => activationDistance;
		[SerializeField] protected BoundingShape bounds;
		[SerializeField] protected float activationDistance = 4f;
		public int flyCountRequired = 0;
		public int importance = 0;

		[Header("Affector Override")]
		public Fly.FlyModifiers modifierOverride;

		[Header("Affector Events")]
		public UnityEvent OnAffectorActivate;
		public UnityEvent OnAffectorDeactivate;
		public UnityEvent OnInsufficientFlies;
		public UnityEvent OnFliesEnter;
		public UnityEvent OnFliesExit;

		protected List<Fly> flies = new();
		protected bool affectorRunning;

		public void SetFlies(List<Fly> contained) {
			if (flies.Count == 0 && contained.Count > 0) {
				OnFliesEnter?.Invoke();
			}
			if (flies.Count > 0 && contained.Count == 0) {
				OnFliesExit?.Invoke();
			}
			// Copy into our own list so callers can safely reuse the passed buffer.
			flies.Clear();
			flies.AddRange(contained);
		}

		protected virtual void Awake() {
			OnAffectorActivate.AddListener(() => affectorRunning = true);
			OnAffectorDeactivate.AddListener(() => affectorRunning = false);
			if (bounds == null) {
				bounds = GetComponent<BoundingShape>();
			}
			if (focusPoint == null) {
				focusPoint = transform;
			}
		}

		protected void Dissolve(FlyAffector affector) {
			OnAffectorActivate.RemoveAllListeners();
			OnAffectorDeactivate.RemoveAllListeners();
			Destroy(affector);
		}

		protected void Dissolve() => Dissolve(this);

		protected virtual void OnDrawGizmosSelected() {
			Gizmos.color = Color.red;
			Gizmos.DrawWireSphere(transform.position, activationDistance);
		}
	}
}