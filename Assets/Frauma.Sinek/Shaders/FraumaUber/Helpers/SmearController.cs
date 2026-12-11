using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="SmearController"]/*'/>
	public class SmearController : MonoBehaviour {
		[SerializeField] private float trailTime = 0.1f;
		[SerializeField] private float smoothing = 15f;

		private Material _materialInstance;
		private Rigidbody body;
		private Vector3 smoothedVelocity;

		private static readonly int PositionID = Shader.PropertyToID("_Position");
		private static readonly int PrevPositionID = Shader.PropertyToID("_Previous_Position");

		void Start() {
			_materialInstance = GetComponent<Renderer>().material;

			if (_materialInstance == null) {
				Debug.LogWarning($"[SmearController] No material found on {gameObject.name}", this);
				return;
			}

			body = GetComponentInParent<Rigidbody>();
			if (body == null)
				Debug.LogWarning($"[SmearController] No Rigidbody found on {gameObject.name} or its parents", this);
		}

		void LateUpdate() {
			if (_materialInstance == null || body == null) return;

			smoothedVelocity = Vector3.Lerp(smoothedVelocity, body.linearVelocity, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

			Vector3 position = transform.position;
			_materialInstance.SetVector(PositionID, position);
			_materialInstance.SetVector(PrevPositionID, position - smoothedVelocity * trailTime);
		}

		void OnDestroy() {
			if (_materialInstance != null)
				Destroy(_materialInstance);
		}
	}
}
