using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Draggable Settings", menuName = "Frauma/Sinek/Draggable Settings", order = 0)]
	public class DraggableAffectorSettings : ScriptableObject {
		public float dragForceMultiplier = 1f;
		// 0 is surface 1 is origin
		[Range(0f, 1f)] public float objectDragPoint = 0.5f;
		[Range(0f, 1f)] public float liftWeight = 0.6f;
		public float maxDragForceMagnitute = 0.5f;
		public float maxAngularSpeedOfAffector = 3;
	}
}