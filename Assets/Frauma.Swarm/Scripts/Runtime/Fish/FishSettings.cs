using UnityEngine;

namespace Frauma.Swarm {
	[CreateAssetMenu(fileName = "Fish Settings", menuName = "Frauma/Swarm/Fish Settings", order = 0)]
	public class FishSettings : SwarmSettings {
		[Header("Collisions")]
		public LayerMask obstacleMask;
		public float boundsRadius = .27f;
		public float avoidCollisionWeight = 10;
		public float collisionAvoidDst = 5;

		[Header("Kinematics")]
		public float animationSpeed = 5;
		public float rotationStrength = 7;
	}
}