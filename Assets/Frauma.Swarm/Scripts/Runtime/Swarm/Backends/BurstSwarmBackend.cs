using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Frauma.Swarm {

	// O(n) equivalent of CpuSwarmBackend: flock fields accumulate across frames, same as the CPU path.
	public class BurstSwarmBackend : ISwarmBackend {

		private NativeArray<BoidState> states;
		private NativeArray<Vector3> totals;
		private int capacity;

		public void Step(Boid[] boids) {
			int count = boids.Length;
			if (count == 0) return;

			EnsureCapacity(count);

			for (int i = 0; i < count; i++) {
				states[i] = new BoidState { position = boids[i].position, forward = boids[i].forward };
			}

			new ReduceJob { states = states, count = count, totals = totals }.Schedule().Complete();

			Vector3 totalForward = totals[0];
			Vector3 totalPosition = totals[1];

			for (int i = 0; i < count; i++) {
				boids[i].numPerceivedFlockmates = count;
				boids[i].avgFlockHeading += totalForward - boids[i].forward;
				boids[i].centreOfFlockmates += totalPosition - boids[i].position;
				boids[i].UpdateData();
			}
		}

		private void EnsureCapacity(int count) {
			if (states.IsCreated && capacity >= count) return;

			DisposeArrays();
			capacity = count;
			states = new NativeArray<BoidState>(count, Allocator.Persistent);
			totals = new NativeArray<Vector3>(2, Allocator.Persistent);
		}

		private void DisposeArrays() {
			if (states.IsCreated) states.Dispose();
			if (totals.IsCreated) totals.Dispose();
		}

		public void Dispose() => DisposeArrays();

		private struct BoidState {
			public Vector3 position;
			public Vector3 forward;
		}

		[BurstCompile]
		private struct ReduceJob : IJob {
			[ReadOnly] public NativeArray<BoidState> states;
			public int count;
			public NativeArray<Vector3> totals;

			public void Execute() {
				Vector3 forward = default;
				Vector3 position = default;
				for (int i = 0; i < count; i++) {
					forward += states[i].forward;
					position += states[i].position;
				}
				totals[0] = forward;
				totals[1] = position;
			}
		}
	}
}
