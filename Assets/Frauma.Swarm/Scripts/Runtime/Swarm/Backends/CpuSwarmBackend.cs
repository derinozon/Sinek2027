namespace Frauma.Swarm {

	// Original MonoBehaviour-driven O(n^2) path, kept as the behaviour reference.
	public class CpuSwarmBackend : ISwarmBackend {

		public void Step(Boid[] boids) {
			for (int id = 0; id < boids.Length; id++) {
				for (int indexB = 0; indexB < boids.Length; indexB++) {
					if (id != indexB) {
						boids[id].numPerceivedFlockmates = boids.Length;
						boids[id].avgFlockHeading += boids[indexB].forward;
						boids[id].centreOfFlockmates += boids[indexB].position;
					}
				}

				boids[id].UpdateData();
			}
		}

		public void Dispose() { }
	}
}
