using UnityEngine;

namespace Frauma.Swarm {
	[CreateAssetMenu(fileName = "Fly Settings", menuName = "Frauma/Swarm/Fly Settings", order = 0)]
	public class FlySettings : SwarmSettings {

		[Header("Custom")]
		public float randomForce = 2;
		public float vibrationRadius = 0.1f;

		[Header("Experimental")]
		public float targetWeightModifier = -1;

		[Header("Focus Settings")]
		public float focusTargetWeightMultiplier = 3;
		public float disperseForce = 600;

		[Header("Buzzing Settings")]
		public AudioClip[] buzzhitClips;
		[Range(0, 2)]
		public float buzzPitchBase = 0.8f;
		[Range(0, 15)]
		public float buzzSmoothingFactor = 5;

		[Header("Physics Settings")]
		public float objectDragForce = 2000f;
		public float objectDropForce = 600f;

		[Header("Object Dragging Settings")]
		public bool disableColliderOnDrag = true;
		
	}
}