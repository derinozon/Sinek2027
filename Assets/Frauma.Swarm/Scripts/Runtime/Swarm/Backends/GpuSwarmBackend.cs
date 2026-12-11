using UnityEngine;

namespace Frauma.Swarm {

	// Paired with BoidCompute.compute; any weight/formula change edits both.
	public class GpuSwarmBackend : ISwarmBackend {

		private const int threadGroupSize = 1024;

		private readonly ComputeShader compute;

		private BoidData[] boidData;
		private ComputeBuffer boidBuffer;

		public GpuSwarmBackend(ComputeShader compute) {
			this.compute = compute;
		}

		public void Step(Boid[] boids) {
			int numBoids = boids.Length;
			if (numBoids == 0) return;

			EnsureBuffers(numBoids);

			for (int i = 0; i < numBoids; i++) {
				boidData[i].position = boids[i].position;
				boidData[i].direction = boids[i].forward;
				// The kernel accumulates into these, so they have to start at zero every dispatch
				boidData[i].flockHeading = Vector3.zero;
				boidData[i].flockCentre = Vector3.zero;
				boidData[i].avoidanceHeading = Vector3.zero;
				boidData[i].numFlockmates = 0;
			}

			boidBuffer.SetData(boidData, 0, 0, numBoids);

			compute.SetBuffer(0, "boids", boidBuffer);
			compute.SetInt("numBoids", numBoids);
			compute.SetFloat("viewRadius", 0);
			compute.SetFloat("avoidRadius", 0);

			int threadGroups = Mathf.CeilToInt(numBoids / (float)threadGroupSize);
			compute.Dispatch(0, threadGroups, 1, 1);

			boidBuffer.GetData(boidData, 0, 0, numBoids);

			for (int i = 0; i < numBoids; i++) {
				boids[i].avgFlockHeading = boidData[i].flockHeading;
				boids[i].centreOfFlockmates = boidData[i].flockCentre;
				boids[i].avgAvoidanceHeading = boidData[i].avoidanceHeading;
				boids[i].numPerceivedFlockmates = boidData[i].numFlockmates;

				boids[i].UpdateData();
			}
		}

		private void EnsureBuffers(int numBoids) {
			if (boidBuffer != null && boidBuffer.count >= numBoids) return;

			boidBuffer?.Release();
			boidData = new BoidData[numBoids];
			boidBuffer = new ComputeBuffer(numBoids, BoidData.Size);
		}

		public void Dispose() {
			boidBuffer?.Release();
			boidBuffer = null;
		}

		private struct BoidData {
			public Vector3 position;
			public Vector3 direction;

			public Vector3 flockHeading;
			public Vector3 flockCentre;
			public Vector3 avoidanceHeading;
			public int numFlockmates;

			public static int Size => sizeof(float) * 3 * 5 + sizeof(int);
		}
	}
}
