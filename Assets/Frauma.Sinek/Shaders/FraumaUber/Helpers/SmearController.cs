using UnityEngine;

namespace Frauma.Sinek {
	public class SmearController : MonoBehaviour {
		private Vector3 _prevPosition;
		private Material _materialInstance;

		private static readonly int PositionID = Shader.PropertyToID("_Position");
		private static readonly int PrevPositionID = Shader.PropertyToID("_Previous_Position");

		void Start() {
			_materialInstance = GetComponent<Renderer>().material;

			if (_materialInstance == null) {
				Debug.LogWarning($"[SmearController] No material found on {gameObject.name}", this);
				return;
			}

			_prevPosition = transform.position;
			// TEMP motion-blur test: re-enable the pass Sinek_MAT disables, on this fly's instance only.
			_materialInstance.SetShaderPassEnabled("MotionVectors", true);
		}

		void LateUpdate() {
			if (_materialInstance == null) return;

			_materialInstance.SetVector(PositionID, transform.position);
			_materialInstance.SetVector(PrevPositionID, _prevPosition);

			_prevPosition = transform.position;
		}

		void OnDestroy() {
			if (_materialInstance != null)
				Destroy(_materialInstance);
		}
	}
}