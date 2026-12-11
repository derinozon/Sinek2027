using Unity.Cinemachine;
using UnityEngine;

namespace Frauma.Sinek {
	[RequireComponent(typeof(CinemachineCamera))]
	public class VCamController : MonoBehaviour {
		
		[Range(0.1f, 10f)]
		public float smoothing = 4f;

		private Transform lazyTarget;
		private CinemachineCamera cam;

		private bool initialized;

		void Awake() {
			Initialize();
		}

		void Update() {
			if (!initialized) {
				Initialize();
			}
			
			var targetPos = transform.position;
			targetPos.y = CameraManager.Instance.camTarget.position.y;
			lazyTarget.position = targetPos;
		}

		void LateUpdate() {
			transform.position = Vector3.Lerp(transform.position, lazyTarget.position, Time.deltaTime * smoothing);
		}

		private void Initialize() {
			lazyTarget = new GameObject(gameObject.name + "LazyTarget").transform;
			lazyTarget.position = transform.position;
			cam = GetComponent<CinemachineCamera>();
			initialized = true;
		}
	}
}