using UnityEngine;
using Frauma.Core;
using Unity.Cinemachine;
using PrimeTween;

namespace Frauma.Sinek {
	public class CameraManager : SingletonBase<CameraManager> {

		public Transform flyTarget, camTarget;
		public CinemachineCamera defaultCamera;
		public CameraSettings settings;

		[Header("Aim Dead Zone")]
		[Tooltip("Screen box the target may move inside without the camera following.\n\n" +
			"Absolute mouse aiming REQUIRES this. With it off the composer pins the fly target to a " +
			"fixed screen position, so the mouse and the camera both try to set the same thing: the " +
			"target slides toward the cursor forever and never arrives. Inside the dead zone the " +
			"camera does not react, so the cursor can place the target exactly.\n\n" +
			"The cost is that the swarm is no longer always dead centre in frame.")]
		[SerializeField] private bool useAimDeadZone;
		[SerializeField] private Vector2 aimDeadZoneSize = new(0.6f, 0.6f);

		// Cinemachine Components
		private CinemachineRecomposer recomposer;
		private CinemachinePositionComposer posComposer;
		private CinemachineBasicMultiChannelPerlin[] perlins;

		// Runtime Modified
		private float targetZoomModifier = 1f;
		private float currentZoomModifier = 1f;
		private Vector2 currentTiltPanModifier = Vector2.zero;

		[Header("Runtime fields")]
		public float animTilt;
		public float animPan;
		public float animZoom;
		public float animScreenPosX;
		public float animScreenPosY;

		private InputSystemManager inputMgr;
		private FlyController flyController;
		private Vector2 moveInput;

		#region Monobehaviour

		void Awake() {
			SetupSingleton();

			if (defaultCamera == null) {
				Debug.LogError("Assign default camera in inspector");
				return;
			}

			perlins = FindObjectsByType<CinemachineBasicMultiChannelPerlin>(FindObjectsInactive.Include);
			recomposer = defaultCamera.GetComponent<CinemachineRecomposer>();
			posComposer = defaultCamera.GetComponent<CinemachinePositionComposer>();
			GetAnimValues();
		}

		void Start() {
			inputMgr = InputSystemManager.Instance;
			flyController = FlyController.Instance;
		}

		void Update() {
			// Follow the steer rather than the stick, so pan/tilt/zoom react to the player
			// whichever input driver is active. Falls back to the stick if there is no controller.
			moveInput = flyController != null ? flyController.Steer : inputMgr.Move.ReadValue<Vector2>();
			MoveCamTarget();
			HandleZoom();
			HandleTiltPan();
			UpdateCameraValues();
		}

		#endregion

		#region Private Methods

		private void GetAnimValues() {
			animTilt = recomposer.Tilt;
			animPan = recomposer.Pan;
			animZoom = recomposer.ZoomScale;
			animScreenPosX = posComposer.Composition.ScreenPosition.x;
			animScreenPosY = posComposer.Composition.ScreenPosition.y;
		}

		private void MoveCamTarget() {
			if (flyTarget != null && camTarget != null) {
				camTarget.position = new Vector3(camTarget.position.x, flyTarget.position.y, camTarget.position.z);
			}
		}

		private void HandleTiltPan() {
			var targetTiltPan = new Vector2(
				moveInput.x * settings.panIntensity,
				moveInput.y * settings.tiltIntensity
			);

			currentTiltPanModifier = Vector2.Lerp(currentTiltPanModifier, targetTiltPan, Time.deltaTime * settings.tiltPanSpeed);
		}

		private void HandleZoom() {
			if (moveInput == Vector2.zero) {
				targetZoomModifier = 1f - settings.zoomValue;
			}
			else {
				targetZoomModifier = 1f;
			}

			currentZoomModifier = Mathf.Lerp(currentZoomModifier, targetZoomModifier, Time.deltaTime * settings.zoomSpeed);
		}

		private void UpdateCameraValues() {
			recomposer.Tilt = currentTiltPanModifier.y + animTilt;
			recomposer.Pan = currentTiltPanModifier.x + animPan;
			recomposer.ZoomScale = currentZoomModifier * animZoom;
			posComposer.Composition.ScreenPosition = new Vector2(animScreenPosX, animScreenPosY);

			posComposer.Composition.DeadZone.Enabled = useAimDeadZone;
			if (useAimDeadZone) {
				posComposer.Composition.DeadZone.Size = aimDeadZoneSize;
			}
		}

		#endregion

		#region Public Methods

		public void ToggleCameraShake(bool active) {
			foreach (var perlin in perlins) {
				perlin.enabled = active;
			}
		}

		public void ChangeCamera(GameObject camera) {
			var allCameras = FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include);
			foreach (var cam in allCameras) {
				cam.gameObject.SetActive(false);
			}
			camera.SetActive(true);
		}

		public void ChangeFOV(float targetFov) {
			Tween.Custom(defaultCamera.Lens.FieldOfView, targetFov, duration: 2f, ease: Ease.OutQuad, onValueChange: newVal => {
				defaultCamera.Lens.FieldOfView = newVal;
			});
		}

		public void ChangeDistance(float targetDist) {
			Tween.Custom(posComposer.CameraDistance, targetDist, duration: 2f, ease: Ease.OutQuad, onValueChange: newVal => {
				posComposer.CameraDistance = newVal;
			});
		}

		#endregion
	}
}