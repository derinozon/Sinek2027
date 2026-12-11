using System;

namespace Frauma.Swarm {
	public interface ISwarmBackend : IDisposable {
		void Step(Boid[] boids);
	}
}
