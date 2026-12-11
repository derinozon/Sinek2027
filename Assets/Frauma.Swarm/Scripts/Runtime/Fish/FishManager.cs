using System;
using UnityEngine;

namespace Frauma.Swarm {
	public class FishManager : SwarmManager {
		public FishSettings settings;
		public Transform target;
		public Fish[] fishes;

		void Start() {
			if (fishes != null) {
				foreach (Fish b in fishes) {
					b.Initialize(settings, target);
				}
			}
		}

		void Update() {
			GetData(fishes);
		}

		public override GameObject[] SpawnSwarm(Func<GameObject> spawnFunc) {
			// Spawn new fishes
			fishes = new Fish[spawnCount];
			var spawnedObjs = new GameObject[spawnCount];
			for (int i = 0; i < spawnCount; i++) {
        		Vector3 spawnPos = transform.position + (UnityEngine.Random.insideUnitSphere * spawnRange);
				spawnedObjs[i] = spawnFunc();
				spawnedObjs[i].transform.position = spawnPos;
				spawnedObjs[i].transform.rotation = Quaternion.identity;
				spawnedObjs[i].transform.parent = transform;
				fishes[i] = spawnedObjs[i].GetComponent<Fish>();
			}
			return spawnedObjs;
		}
	}
}