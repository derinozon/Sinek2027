using UnityEngine;
using Frauma.Core;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class FlyController : SingletonBase<FlyController> {

		private const float FOCUS_CD = 0.15f;

		[Header("References")]
		public FlyManager flyManager;
		[SerializeField] private GameplayCursor cursor;
		[SerializeField] private FlyCart cart;

		public enum InputMode {
			Gamepad,
			Mouse,
			Auto,
		}

		[Header("Input")]
		[Tooltip("Which device drives the swarm. Auto follows whichever the player last used.")]
		[SerializeField] private InputMode inputMode = InputMode.Auto;
		[Tooltip("Tuning for both drivers.")]
		[SerializeField] private FlyInputSettings inputSettings;

		[Header("Fly Target")]
		[SerializeField] private Transform flyTarget;
		[SerializeField] private float flyTargetMoveSpeed = 2f;

		[Header("Target Bounds")]
		[SerializeField] private LayerMask boundsMask; // "Bounds"
		[SerializeField] private float collisionOffset = 0.001f;

		public Transform Target => flyTarget;

		public Vector2 Steer { get; private set; }

		private Camera mainCam;
		private LevelManager levelManager;

		private Vector2 inputMultiplier = Vector2.one;
		private float flyTargetY;
		private Vector3 prevFlyTargetPos;
		private bool canFocus = true;
		private bool warnedAboutSettings;

		private GamepadFlyInput gamepadDriver;
		private MouseFlyInput mouseDriver;
		private FlyInputDriver activeDriver;
		private bool autoPrefersMouse;

		private FlyInputContext InputContext =>
			new(mainCam, cart, flyTarget, levelManager.levelData.levelFloor, levelManager.levelData.levelCeiling);

		#region Monobehaviour

		void Awake() {
			SetupSingleton();
			prevFlyTargetPos = flyTarget.position;
			flyTargetY = flyTarget.position.y;
			cursor.SetupCursor();
		}

		void Start() {
			mainCam = Camera.main;
			levelManager = LevelManager.Instance;

			if (inputSettings != null) {
				gamepadDriver = new GamepadFlyInput(inputSettings.gamepad);
				mouseDriver = new MouseFlyInput(inputSettings.mouse);
			}

			if (flyManager != null) {
				flyManager.InitFlies();
				flyManager.OnFliesChange += SetupAffectors;
				SetupAffectors();
			}
		}

		void Update() {
			flyManager.UpdateFlies();

			var input = ReadInput();
			if (cart) {
				DriveCart(Vector2.Scale(input.Steer, inputMultiplier));
			}

			UpdateCursor(input.CursorStrength);
			PollFocus();
			ResolveTargetCollision();
		}

		void OnDrawGizmosSelected() {
			if (!Application.isPlaying || activeDriver == null || !cart || !flyTarget) return;
			if (!activeDriver.TryGetAimPoint(InputContext, out var aim)) return;

			Gizmos.color = Color.yellow;
			Gizmos.DrawWireSphere(aim, 0.06f);
			Gizmos.DrawLine(flyTarget.position, aim);
		}

		#endregion

		#region Input

		private FlyInputSample ReadInput() {
			if (inputSettings == null || !cart) {
				if (inputSettings == null && !warnedAboutSettings) {
					Debug.LogError("FlyController has no Fly Input Settings assigned.", this);
					warnedAboutSettings = true;
				}
				Steer = Vector2.zero;
				return FlyInputSample.None;
			}

			var driver = ResolveDriver();
			if (driver != activeDriver) {
				activeDriver = driver;
				// Let the incoming driver pick up from where the swarm already is, so handing over
				// between devices does not jerk the target.
				activeDriver.Initialize(InputContext);
			}

			var sample = activeDriver.Read(InputContext);
			Steer = sample.Steer;
			return sample;
		}

		private FlyInputDriver ResolveDriver() {
			return inputMode switch {
				InputMode.Gamepad => gamepadDriver,
				InputMode.Mouse => mouseDriver,
				_ => AutoDriver(),
			};
		}

		private FlyInputDriver AutoDriver() {
			var input = InputSystemManager.Instance;
			var auto = inputSettings.auto;

			var stick = input.Move?.ReadValue<Vector2>() ?? Vector2.zero;

			if (stick.magnitude >= auto.stickActivity) {
				autoPrefersMouse = false;
			}
			else if (input.PointerDelta.magnitude >= auto.pointerActivity) {
				autoPrefersMouse = true;
			}

			return autoPrefersMouse ? mouseDriver : gamepadDriver;
		}

		private void DriveCart(Vector2 steer) {
			cart.moveSpeed = steer.x * flyTargetMoveSpeed;

			flyTargetY += steer.y * flyTargetMoveSpeed * Time.deltaTime;
			SyncTargetToCart();
		}

		private void SyncTargetToCart() {
			flyTargetY = Mathf.Clamp(flyTargetY, levelManager.levelData.levelFloor, levelManager.levelData.levelCeiling);
			cart.TargetAltitude = flyTargetY;

			var cartPos = cart.Position;
			// On the ceiling loop the target rides at the loop's height; the cart blends the two.
			var y = Mathf.Lerp(flyTargetY, cart.LoopHeight, cart.Blend);
			flyTarget.position = new Vector3(cartPos.x, y, cartPos.z);
		}

		public void MoveFlyTarget(Vector3 position) {
			cart.MovePosition(cart.splineManager.GetNearestPositionInSpline(position));
			flyTargetY = position.y;
			SyncTargetToCart();

			// Re-seed the driver, or one still aiming at the old spot steers straight back to it.
			activeDriver?.Initialize(InputContext);
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="FlyController.TeleportFlyTarget"]/*'/>
		public void TeleportFlyTarget(Vector3 position) {
			MoveFlyTarget(position);
			prevFlyTargetPos = flyTarget.position;
		}

		public void SetInputMultiplier(Vector2 v) => inputMultiplier = v;

		public void FreezeXAxis(bool b) => SetInputMultiplier(b ? Vector2.up : Vector2.one);

		public void SetCeilingHeight(float f) => levelManager.levelData.levelCeiling = f;

		#endregion

		#region Focus

		private void PollFocus() {
			if (!canFocus) return;

			if (InputSystemManager.Instance.WasFocusPressedThisFrame()) {
				flyManager.EnterFocusMode();
			}
			if (InputSystemManager.Instance.WasFocusReleasedThisFrame()) {
				flyManager.ExitFocusMode();

				canFocus = false;
				Invoke(nameof(RegainFocus), FOCUS_CD);
			}
		}

		private void RegainFocus() => canFocus = true;

		#endregion

		#region Cursor

		private void UpdateCursor(float inputStrength) {
			var strength = inputStrength;

			if (flyManager.connectedAffector != null) {
				if (flyManager.isFocused) {
					strength = 0f;
				}
				else {
					strength = 1f;
					cursor.Wave();
				}
			}

			cursor.UpdateCursor(strength);
			cursor.movePos = flyTarget.position;
			cursor.lookPos = mainCam.transform.position;
		}

		private void ResolveTargetCollision() {
			Vector3 currentPos = flyTarget.position;
			Vector3 dir = currentPos - prevFlyTargetPos;
			float dist = dir.magnitude;

			if (dist <= 0.0001f) {
				prevFlyTargetPos = currentPos;
				return;
			}

			dir /= dist;

			if (Physics.SphereCast(prevFlyTargetPos, cursor.Radius, dir, out RaycastHit hit, dist, boundsMask)) {
				flyTarget.position = hit.point + hit.normal * (cursor.Radius + collisionOffset);
			}

			prevFlyTargetPos = flyTarget.position;
		}

		#endregion

		private void SetupAffectors() {
			var flies = flyManager.Flies;
			var flyList = new Fly[flies.Count];
			for (int i = 0; i < flies.Count; i++) {
				flyList[i] = flies[i];
			}
			AffectorManager.Instance.SetupAffectors(flyList);
		}
	}
}
