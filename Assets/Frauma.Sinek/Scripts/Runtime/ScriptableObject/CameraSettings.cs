using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Camera Settings", menuName = "Frauma/Sinek/Camera Settings")]
	public class CameraSettings : ScriptableObject {
		public float zoomValue = 0.12f;
		public float zoomSpeed = 0.8f;
		public float tiltPanSpeed = 0.8f;
		public float tiltIntensity = -5f;
		public float panIntensity = 5f;
	}
}