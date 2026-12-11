using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Events;
using Frauma.Core;

namespace Frauma.Swarm {
	[RequireComponent(typeof(Rigidbody))]
	public partial class Fly : Boid {

		[System.Serializable]
		public struct FlyModifiers {
			public float targetMultiplier;
		}

		// ShapeshiftAffector overwrites this; exiting play mode mid-shapeshift would leak the override.
		[AutoStaticsCleanup]
		public static FlyModifiers modifiers = new() {
			targetMultiplier = 1f,
		};

		[HideInInspector] public bool canMoveRandomly;
		public bool active = true;

		public FlySettings Settings { get => settings; set => settings = value; }
		public FlyManager ConnectedManager => manager;
		public Rigidbody Body => rb;
		public SphereCollider Collider => col;

		[SerializeField] private AudioSource buzzSource;
		[SerializeField] private AudioSource buzzhitSource;
		private FlyManager manager;
		private StateMachine stateMachine;

		private Transform gfx;
		private SphereCollider col;

		private bool landed;
		private FlySettings settings;

		// Layer caches
		private int flyLayer, affectorLayer, defaultLayer;

		public UnityEvent<Collider> TriggerEnterEvent;

		#region Monobehaviour

		void Awake() {
			cachedTransform = transform;
			gfx = transform.GetChild(0);
			rb = GetComponent<Rigidbody>();
			col = GetComponent<SphereCollider>();

			flyLayer = LayerMask.NameToLayer("Fly");
			affectorLayer = LayerMask.NameToLayer("Affector");
			defaultLayer = LayerMask.NameToLayer("Default");
		}

		void OnCollisionEnter(Collision other) {
			stateMachine?.OnCollisionEnter(other);
			BuzzOnCollision();
			if (other.gameObject.layer == affectorLayer) {
				landed = true;
			}
		}

		void OnCollisionExit(Collision other) {
			if (other.gameObject.layer == affectorLayer) {
				landed = false;
			}
		}

		void FixedUpdate() => stateMachine?.FixedUpdate();

		void LateUpdate() {
			stateMachine?.LateUpdate();
			gfx.localRotation = Quaternion.Inverse(cachedTransform.rotation);
		}

		void OnTriggerEnter(Collider col) => TriggerEnterEvent?.Invoke(col);

#if UNITY_EDITOR
		void OnDrawGizmos() {
			var current = stateMachine?.GetCurrentState();
			if (current == null) return;
			var pos = cachedTransform.position;
			UnityEditor.Handles.Label(pos, current.GetType().Name);
			Debug.DrawLine(pos, pos + velocity, Color.red);
			Debug.DrawLine(pos, pos + acceleration.normalized * 0.1f, Color.magenta);
		}
#endif

		#endregion

		#region Public Methods

		public void Initialize(FlyManager manager, FlySettings settings, Transform target) {
			this.target = target;
			this.manager = manager;
			Settings = settings;
			InitializeBoid(settings);
			SetupStateMachine();
		}

		// Checks if the current state is the given type
		public bool CheckState<T>() where T : IState => stateMachine.GetCurrentState() is T;

		// Adds a minor force in the center to push the flies outside
		public void DisperseFlies() {
			// Vector3 offsetToFlockmatesCentre = centreOfFlockmates - position;
			Vector3 offsetToFlockmatesCentre = target.position - position;
			acceleration += SteerTowards(-offsetToFlockmatesCentre.normalized, Settings) * Settings.disperseForce;
			velocity += acceleration * Time.deltaTime;
		}

		public void EndLanding() {
			velocity = acceleration = Vector3.zero;
			rb.linearVelocity = velocity;
			landed = false;
		}

		public override void UpdateData() {
			if (!active) return;
			stateMachine?.Update();
			if (buzzSource) buzzSource.pitch = CalculateDynamicBuzz();

			acceleration = Vector3.zero;

			if (target != null) {
				// Experimental
				var targetMod = Settings.targetWeightModifier * manager.FlyCount;
				var focusMod = manager.isFocused ? Settings.focusTargetWeightMultiplier : 1;

				Vector3 offsetToTarget = target.position - position;
				acceleration = SteerTowards(offsetToTarget, Settings) * (Settings.targetWeight + targetMod) * focusMod * modifiers.targetMultiplier;

				if (canMoveRandomly) {
					acceleration += RandomSteer();
					gfx.localPosition = Random.onUnitSphere * Settings.vibrationRadius;
				}
			}

			if (!Settings.disableColliderOnDrag || !CheckState<LandedState>()) {
				ComputeAccelerationFromRules(Settings);
				ComputeVelocityFromRules(Settings);
				ApplyVelocity(Settings);
			}

			UpdatePositionField();
		}

		public void Die() {
			gameObject.layer = defaultLayer;

			// Ragdoll effect
			rb.linearVelocity = rb.angularVelocity = Vector3.zero;
			rb.isKinematic = false;
			rb.useGravity = true;

			Destroy(buzzSource);
			Destroy(buzzhitSource);
			Destroy(this);
		}

		#endregion

		#region Private Methods

		private void DisableAudio() {
			buzzSource.enabled = buzzhitSource.enabled = false;
		}

		private void BuzzOnCollision() {
			if (buzzhitSource && col.gameObject.layer != flyLayer && Settings.buzzhitClips.Length > 0) {
				buzzhitSource.pitch = CalculateDynamicBuzz();
				var randomNum = Random.Range(0, Settings.buzzhitClips.Length);
				buzzhitSource.PlayOneShot(Settings.buzzhitClips[randomNum]);
			}
		}

		// Todo: Optimize this into a SO state machine
		private void SetupStateMachine() {
			stateMachine = new StateMachine();
			var flying = new FlyingState(this);
			var focus = new FocusState(this);
			var landing = new LandedState(this);
			var seeking = new SeekingState(this);

			stateMachine.AddAnyTransition(flying, new FuncPredicate(() => !manager.isFocused));
			stateMachine.AddTransition(flying, focus, new FuncPredicate(() => manager.isFocused && manager.connectedAffector == null));
			stateMachine.AddTransition(flying, seeking, new FuncPredicate(() => manager.isFocused && manager.connectedAffector != null));

			// var landingPred = Vector3.Distance(cachedTransform.position, target.position) < col.radius + 0.35f;
			// var landingPred = lastCollision?.gameObject.layer == LayerMask.NameToLayer("Affector");

			bool CheckLanding(float dist) {
				return Vector3.Distance(cachedTransform.position, target.position) < col.radius + dist;
			}

			stateMachine.AddTransition(seeking, landing, new FuncPredicate(() => landed));
			// stateMachine.AddTransition(seeking, landing, new FuncPredicate(() => CheckLanding(0.01f)));
			// stateMachine.AddTransition(landing, seeking, new FuncPredicate(() => !CheckLanding(0.075f)));
			stateMachine.AddTransition(landing, seeking, new FuncPredicate(() => !CheckLanding(0.12f)));
			stateMachine.SetState(flying);
		}

		private float CalculateDynamicBuzz() =>
			Settings.buzzPitchBase + Mathf.Lerp(0f, 2f, velocity.magnitude * Time.deltaTime * Settings.buzzSmoothingFactor);

		private Vector3 RandomSteer() => Random.onUnitSphere * Settings.randomForce;

		#endregion
	}
}




// For reference
// public void Land() {
// 	// cachedTransform.position = target.position;
// 	canMoveRandomly = false;

// 	rb.position = target.position;
// 	rb.angularVelocity = rb.linearVelocity = Vector3.zero;
// 	velocity = acceleration = Vector3.zero;
// 	rb.freezeRotation = true;

// 	var joint = gameObject.AddComponent<SpringJoint>();
// 	joint.spring = 0;
// 	joint.anchor = target.position;
// 	joint.connectedBody = manager.connectedAffector.GetComponent<Rigidbody>();
// 	joint.enableCollision = false;

// 	target = manager.Target;
// 	// col.enabled = false;
// 	// Destroy(this);
// 	// Stick(lastCollision);
// }
