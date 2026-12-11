using System;
using UnityEngine;

namespace Frauma.Swarm {
	public class SwarmManager : MonoBehaviour {

		public enum Backend {
			CPU,
			GPU,
			Burst
		}

		public Backend backend = Backend.CPU;

		public ComputeShader compute;

		// Editor Properties
		[HideInInspector] public GameObject boidPrefab;
		[HideInInspector] public int spawnCount;
		[HideInInspector][Range(0, 10)] public float spawnRange = 0.5f;
		// [HideInInspector] public bool randomizeSize = false;
		[HideInInspector] public float minBoidSize = 1f;
		[HideInInspector] public float maxBoidSize = 1f;

		[SerializeField] private FrameIntervalManager frame = new();

		private ISwarmBackend backendImpl;
		private Backend activeBackend;

		void OnDestroy() {
			backendImpl?.Dispose();
			backendImpl = null;
		}

		public virtual void GetData(Boid[] boids) {
			if (!frame.Step()) return;
			if (boids == null || boids.Length == 0) return;

			ResolveBackend().Step(boids);
		}

		private ISwarmBackend ResolveBackend() {
			if (backendImpl != null && activeBackend == backend) return backendImpl;

			backendImpl?.Dispose();
			activeBackend = backend;
			backendImpl = CreateBackend(backend);
			return backendImpl;
		}

		private ISwarmBackend CreateBackend(Backend type) {
			switch (type) {
				case Backend.GPU:
					if (compute != null) return new GpuSwarmBackend(compute);
					Debug.LogWarning("SwarmManager: GPU backend selected but no compute shader assigned; using CPU.", this);
					return new CpuSwarmBackend();
				case Backend.Burst:
					return new BurstSwarmBackend();
				default:
					return new CpuSwarmBackend();
			}
		}

		public virtual GameObject[] SpawnSwarm(Func<GameObject> spawnFunc) {
			var spawnedObjs = new GameObject[spawnCount];
			for (int i = 0; i < spawnCount; i++) {
				spawnedObjs[i] = spawnFunc != null ? spawnFunc() : Instantiate(boidPrefab);
				spawnedObjs[i].transform.SetPositionAndRotation(transform.position, Quaternion.identity);
				spawnedObjs[i].transform.SetParent(transform);
			}
			return spawnedObjs;
		}

		[System.Serializable]
		public class FrameIntervalManager {
			[Range(1, 59)] public int updateInterval = 1;
			private int frameCounter = 0;

			public bool Step() {
				if (++frameCounter < updateInterval) return false;
				frameCounter = 0;
				return true;
			}
		}
	}
}
