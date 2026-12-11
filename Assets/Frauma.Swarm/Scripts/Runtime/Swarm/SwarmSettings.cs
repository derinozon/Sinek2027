using UnityEngine;

namespace Frauma.Swarm {
	[CreateAssetMenu(fileName = "SwarmSettings", menuName = "Frauma/Swarm/SwarmSettings", order = 0)]
	public class SwarmSettings : ScriptableObject {
		// Settings
		public float minSpeed = 2;
		public float maxSpeed = 5;
		public float maxSteerForce = 3;

		public float alignWeight = 1;
		public float cohesionWeight = 1;
		public float seperateWeight = 1;

		public float targetWeight = 1;

		[Header("Perception")]
		public bool ignorePerception = true;
		public float perceptionRadius = 2.5f;
		public float avoidanceRadius = 1;
	}
}