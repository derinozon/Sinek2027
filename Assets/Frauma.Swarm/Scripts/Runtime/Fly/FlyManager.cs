using System;
using System.Collections.Generic;
using Frauma.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frauma.Swarm {

	public class FlyManager : SwarmManager {

		public Action OnFliesChange;

		public FlyAffector connectedAffector;
		[Header("Gameplay Settings")]
		public FlySettings settings;

		public int FlyCount => flies.Length;
		public IReadOnlyList<Fly> Flies => flies;
		[SerializeField] protected Fly[] flies;
		public bool isFocused = false;

		[SerializeField] private FlyRenderer flyRenderer = new();

		void OnEnable() => FakeVolumetric.OnDrawShadowCasters += DrawShadowCasters;

		void OnDisable() => FakeVolumetric.OnDrawShadowCasters -= DrawShadowCasters;

		void LateUpdate() => flyRenderer.Render(flies);

		void DrawShadowCasters(CommandBuffer cmd, Material material) => flyRenderer.DrawShadows(cmd, material, flies);

		public Transform Target {
			get => target;

			set {
				target = value;
				foreach (var fly in flies) {
					fly.target = target;
				}
			}
		}
		[SerializeField] protected Transform target;

		public void AddFlies(Fly[] flies) {
			foreach (Fly fly in flies) {
				fly.Initialize(this, settings, target);
			}
			var combined = new Fly[FlyCount + flies.Length];
			Array.Copy(this.flies, 0, combined, 0, FlyCount);
			Array.Copy(flies, 0, combined, FlyCount, flies.Length);
			this.flies = combined;
			OnFliesChange?.Invoke();
		}

		public void KillFly(Fly fly) {
			if (fly == null) return;

			List<Fly> flyList = new(flies);

			if (flyList.Contains(fly)) {
				flyList.Remove(fly);
				flies = flyList.ToArray();

				fly.Die();
				OnFliesChange?.Invoke();
			}
		}

		// Destroys every fly GameObject and empties the swarm. Used to reset between benchmark runs.
		public void ClearFlies() {
			if (flies != null) {
				foreach (var fly in flies) {
					if (fly != null) Destroy(fly.gameObject);
				}
			}
			flies = Array.Empty<Fly>();
			connectedAffector = null;
			OnFliesChange?.Invoke();
		}

		public void UpdateFlies() => GetData(flies);

		public void InitFlies() {
			if (flies != null) {
				foreach (var fly in flies) {
					fly.Initialize(this, settings, target);
				}
			}
		}

		public void EnterFocusMode() {
			isFocused = true;
			
			if (connectedAffector != null && connectedAffector.enabled) {
				if (FlyCount >= connectedAffector.flyCountRequired) {
					connectedAffector.OnAffectorActivate?.Invoke();
				}
				else {
					connectedAffector.OnInsufficientFlies?.Invoke();
					isFocused = false;
				}
			}
		}

		public void ExitFocusMode() {
			isFocused = false;
			
			if (connectedAffector != null && connectedAffector.enabled && FlyCount >= connectedAffector.flyCountRequired) {
				connectedAffector?.OnAffectorDeactivate.Invoke();
			}
		}

		public override GameObject[] SpawnSwarm(Func<GameObject> spawnFunc) {
			var spawnedObjs = base.SpawnSwarm(spawnFunc);
			flies = new Fly[spawnCount];
			for (int i = 0; i < spawnCount; i++) {
				spawnedObjs[i].transform.position = transform.position + (UnityEngine.Random.insideUnitSphere * spawnRange);
				spawnedObjs[i].transform.localScale = Vector3.one * UnityEngine.Random.Range(minBoidSize, maxBoidSize);
				flies[i] = spawnedObjs[i].GetComponent<Fly>();
			}
			return spawnedObjs;
		}
	}
}