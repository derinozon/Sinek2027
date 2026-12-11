using UnityEngine;
using Frauma.Core;
using Frauma.Swarm;
using System.Collections.Generic;
using System;

namespace Frauma.Sinek {
	public class AffectorManager : SingletonBase<AffectorManager> {

		private FlyAffector[] allAffectors;
		private Fly[] flies;
		private FlyManager flyManager;
		private UIManager uiManager;
		private InteractiveAffector hintAffector = null;

		// Reused each frame to avoid per-affector allocations in EvaluateAffectors.
		private readonly List<Fly> containedBuffer = new();

		void Awake() {
			SetupSingleton();
		}

		void Start() {
			flyManager = FlyController.Instance.flyManager;
			uiManager = UIManager.Instance;
		}

		void Update() {
			// Maybe causes issue
			// AffectorOptimizer();
			EvaluateAffectors();
			if (hintAffector != null) {
				uiManager.hint.UpdatePosition(hintAffector);
			}
		}

		private void EvaluateAffectors() {
			if (allAffectors == null || allAffectors.Length == 0) return;

			foreach (var affector in allAffectors) {
				if (affector == null || !affector.enabled)
					continue;

				if (affector.flyWatchlist == null || affector.flyWatchlist.Length == 0)
					continue;

				if (Vector3.Distance(affector.flyWatchlist[0].centreOfFlockmates, affector.Bounds.WorldCenter) >= affector.ActivationDistance)
					continue;

				containedBuffer.Clear();
				foreach (var fly in affector.flyWatchlist) {
					if (affector.Bounds.ContainsPoint(fly.position)) {
						containedBuffer.Add(fly);
						if (fly.ConnectedManager.connectedAffector == null) {
							ConnectAffector(fly.ConnectedManager, affector);
						}
						else {
							if (affector.importance >= fly.ConnectedManager.connectedAffector.importance) {
								ConnectAffector(fly.ConnectedManager, affector);
							}
						}
					}
				}

				if (containedBuffer.Count == 0 && affector.flyWatchlist[0].ConnectedManager.connectedAffector == affector) {
					affector.flyWatchlist[0].ConnectedManager.connectedAffector = null;
				}

				// maintain internal list in case any downstream logic inspects it
				affector.SetFlies(containedBuffer);
			}
		}

		private void ConnectAffector(FlyManager mgr, FlyAffector affector) {
			mgr.connectedAffector = affector;

			if (affector is InteractiveAffector interactiveAffector) {
				hintAffector = interactiveAffector;
			}
		}

		public void SetupAffectors(Fly[] flyList) {
			flies = flyList;
			allAffectors = FindObjectsByType<FlyAffector>(FindObjectsInactive.Exclude);
			foreach (var affector in allAffectors) {
				affector.flyWatchlist = flies;
			}
		}

		private void AffectorOptimizer() {
			if (flies == null || flies.Length == 0) return;

			// Skip the algorithm if there is a connected affector
			var connectedAffector = flies[0].ConnectedManager.connectedAffector;
			if (connectedAffector != null) {
				foreach (var affector in allAffectors) {
					affector.enabled = false;
				}
				connectedAffector.enabled = true;
				return;
			}

			if (allAffectors.Length > 0) {
				float closestDist = Mathf.Infinity;
				FlyAffector closestAffector = allAffectors[0];
				var flockCenter = flies[0].centreOfFlockmates;

				foreach (var affector in allAffectors) {
					// If an affector has been destroyed bail
					if (affector == null) {
						SetupAffectors(flies);
						return;
					}

					var dist = Vector3.Distance(affector.focusPoint.position, flockCenter);
					if (dist < closestDist) {
						closestDist = dist;
						closestAffector = affector;
					}
					affector.enabled = false;
				}
				closestAffector.enabled = true;
			}
		}
	}
}