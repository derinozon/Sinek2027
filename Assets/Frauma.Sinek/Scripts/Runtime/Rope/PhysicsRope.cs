using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="PhysicsRope"]/*'/>
	public class PhysicsRope : MonoBehaviour {

		// One end of the rope: a fixed point, a point riding a kinematic body, or a point on a dynamic body.
		private sealed class Anchor {
			public readonly Transform point;
			public readonly Rigidbody body;
			// The attachment point in the body's transform space, or in world space without a body. Used by the tether.
			public readonly Vector3 local;
			// The attachment point relative to the body's centre of mass, in the body's rotation space.
			private readonly Vector3 offset;

			// Positional impulses the rope put on this end during the last step, each over its substep length.
			public Vector3 impulse;

			// True for a dynamic body, false for a kinematic body or the world.
			private bool simulated;
			private Vector3 fixedPosition;
			// The stand-in for a dynamic body during a step; see docs.xml.
			private Vector3 com, velocity, angularVelocity, shift, invInertia;
			private Quaternion rotation, inertiaRotation, turn;
			private float invMass;

			public Anchor(Transform point) {
				this.point = point;
				body = point.GetComponentInParent<Rigidbody>();
				local = body ? body.transform.InverseTransformPoint(point.position) : point.position;
				if (body) {
					offset = Quaternion.Inverse(body.rotation) * (point.position - body.worldCenterOfMass);
				}
			}

			public void Begin() {
				impulse = Vector3.zero;
				simulated = body && !body.isKinematic;
				if (!simulated) {
					fixedPosition = point.position;
					return;
				}
				com = body.worldCenterOfMass;
				rotation = body.rotation;
				velocity = body.linearVelocity;
				angularVelocity = body.angularVelocity;
				invMass = 1f / body.mass;
				var inertia = body.inertiaTensor;
				invInertia = new Vector3(Reciprocal(inertia.x), Reciprocal(inertia.y), Reciprocal(inertia.z));
				inertiaRotation = body.inertiaTensorRotation;
				shift = Vector3.zero;
				turn = Quaternion.identity;
			}

			public Vector3 Position(float t) => simulated ? com + velocity * t + shift + RotationAt(t) * offset : fixedPosition;

			// How easily the point moves along n: its generalised inverse mass, zero when it cannot move.
			public float InverseMass(Vector3 n, float t) {
				if (!simulated) return 0f;
				var arm = Vector3.Cross(RotationAt(t) * offset, n);
				return invMass + Vector3.Dot(arm, InverseInertia(arm, t));
			}

			// Applies a positional impulse (mass times distance) to the point.
			public void Push(Vector3 p, float t, float h) {
				impulse += p / h;
				if (!simulated) return;
				shift += p * invMass;
				var spin = InverseInertia(Vector3.Cross(RotationAt(t) * offset, p), t);
				var angle = spin.magnitude;
				if (angle > 1e-9f) {
					turn = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, spin / angle) * turn;
				}
			}

			// Hands the rope's corrections to PhysX as a change in velocity.
			public void End(float dt) {
				if (!simulated) return;
				body.AddForce(Vector3.ClampMagnitude(shift / dt, MaxVelocityChange), ForceMode.VelocityChange);
				turn.ToAngleAxis(out var angle, out var axis);
				if (angle > 180f) angle -= 360f;
				if (Mathf.Abs(angle) > 1e-4f) {
					body.AddTorque(Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad / dt), MaxAngularChange), ForceMode.VelocityChange);
				}
			}

			private Quaternion RotationAt(float t) {
				var angle = angularVelocity.magnitude * t;
				var spun = angle > 1e-7f ? Quaternion.AngleAxis(angle * Mathf.Rad2Deg, angularVelocity.normalized) * rotation : rotation;
				return turn * spun;
			}

			private Vector3 InverseInertia(Vector3 v, float t) {
				var frame = RotationAt(t) * inertiaRotation;
				return frame * Vector3.Scale(Quaternion.Inverse(frame) * v, invInertia);
			}

			private static float Reciprocal(float value) => value > 1e-9f ? 1f / value : 0f;
		}

		private const int MaxContacts = 4;
		private const float MaxSpeed = 50f;
		private const float MaxVelocityChange = 20f;
		private const float MaxAngularChange = 50f;
		// Fraction of their velocity the particles lose per second, as air resistance.
		private const float Damping = 0.2f;

		[Header("Attachments")]
		[Tooltip("Where the rope starts. It hangs from the Rigidbody this Transform belongs to, or from the world if there is none. Winches reel at this end.")]
		[SerializeField] private Transform start;
		[Tooltip("Where the rope ends, attached the same way as the start.")]
		[SerializeField] private Transform end;

		[Header("Links")]
		[Tooltip("Longest a link may be. The distance between start and end is split into equal links.")]
		[SerializeField, Min(0.01f)] private float linkLength = 0.15f;
		[Tooltip("Collision radius of the rope.")]
		[SerializeField, Min(0.001f)] private float radius = 0.03f;
		[Tooltip("Mass of the rope as built, shared equally between the links.")]
		[SerializeField, Min(0.001f)] private float mass = 1f;
		[Tooltip("Roll of each link against the previous one, in degrees. 90 alternates chain links, 0 suits a rope.")]
		[SerializeField] private float linkTwist = 90f;
		[Tooltip("Placed on every link with its Z axis along the rope. Visual only.")]
		[SerializeField] private GameObject linkVisual;

		[Header("Simulation")]
		[Tooltip("Solver steps per physics step. More keeps the rope from stretching under heavy loads.")]
		[SerializeField, Range(1, 40)] private int substeps = 12;
		[Tooltip("How much the rope grips what it rests on or wraps around. 0 slides freely.")]
		[SerializeField, Range(0f, 1f)] private float friction = 0.5f;
		[Tooltip("Layers the rope passes through, so the swarm cannot shove it around.")]
		[SerializeField] private LayerMask ignoreLayers;

		private Anchor head, tail;
		private GameObject container;
		private SphereCollider probe;
		private ConfigurableJoint tether;
		private readonly List<Transform> visuals = new();
		private readonly Collider[] overlaps = new Collider[8];

		// Particle 0 is the start and particle count - 1 the end; the ones between are free.
		private Vector3[] positions, previous, velocities;
		private int count;
		private float rest;
		// Rest length of the first segment, which reeling changes.
		private float firstRest;
		private float particleMass, particleInverseMass;
		// Keeps each link's roll as links are reeled in and out.
		private float twistOffset;
		// Orientation of the first link's visual, carried from frame to frame so it never flips.
		private Quaternion frame;
		private Vector3 pull;

		private int[] contactCounts;
		private Vector3[] contactNormals, contactPoints, contactVelocities, contactImpulses;
		private float[] contactOffsets;
		private Rigidbody[] contactBodies;

		private float Margin => radius * 0.5f;

		#region MonoBehaviour

		void Reset() {
			ignoreLayers = LayerMask.GetMask("Fly", "FlyInteraction", "Bounds");
		}

		void Awake() {
			if (!start || !end || Vector3.Distance(start.position, end.position) < 0.001f) {
				Debug.LogError("PhysicsRope needs a start and an end apart from each other.", this);
				enabled = false;
				return;
			}
			Build();
		}

		void OnEnable() {
			if (!container) return;

			container.SetActive(true);
			CreateTether();
		}

		void OnDisable() {
			if (container) container.SetActive(false);
			if (tether) Destroy(tether);
		}

		void OnDestroy() {
			if (container) Destroy(container);
		}

		void FixedUpdate() {
			Step(Time.fixedDeltaTime);
		}

		void LateUpdate() {
			UpdateVisuals();
		}

		void OnDrawGizmos() {
			if (!start || !end) return;

			Gizmos.color = Color.yellow;
			if (count < 2) {
				Gizmos.DrawLine(start.position, end.position);
				return;
			}
			for (int i = 0; i < count - 1; i++) {
				Gizmos.DrawLine(positions[i], positions[i + 1]);
			}
		}

		#endregion

		#region Public

		/// <include file='Docs/docs.xml' path='docs/member[@name="PhysicsRope.Length"]/*'/>
		public float Length {
			get => firstRest + (count - 2) * rest;
			set {
				if (count < 2) return;

				firstRest = Mathf.Max(value, rest) - (count - 2) * rest;
				while (firstRest > rest) {
					InsertAfterStart();
					firstRest -= rest;
				}
				while (firstRest < rest * 0.05f && count > 2) {
					RemoveAfterStart();
					firstRest += rest;
				}
				if (tether) {
					tether.linearLimit = new SoftJointLimit { limit = Length };
				}
			}
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="PhysicsRope.StartPull"]/*'/>
		public Vector3 StartPull {
			get {
				if (!isActiveAndEnabled) return Vector3.zero;

				var total = pull;
				if (tether) {
					total += tether.currentForce.magnitude * (end.position - start.position).normalized;
				}
				return total;
			}
		}

		#endregion

		#region Private

		private void Build() {
			head = new Anchor(start);
			tail = new Anchor(end);

			var span = end.position - start.position;
			var segments = Mathf.CeilToInt(span.magnitude / linkLength);
			rest = firstRest = span.magnitude / segments;
			count = segments + 1;
			particleMass = mass / segments;
			particleInverseMass = 1f / particleMass;
			EnsureCapacity(count);
			for (int i = 0; i < count; i++) {
				positions[i] = previous[i] = start.position + span * ((float)i / segments);
				velocities[i] = Vector3.zero;
			}
			frame = Quaternion.FromToRotation(Vector3.forward, span);

			// Parenting to the rope first puts the container in the rope's scene; see docs.xml.
			container = new GameObject($"[Rope] {name}");
			container.transform.SetParent(transform, false);
			container.transform.SetParent(null, false);

			// ComputePenetration only works with an enabled collider; this one sits far below the level.
			var probeObject = new GameObject("Probe") { layer = LayerMask.NameToLayer("Ignore Raycast") };
			probeObject.transform.SetParent(container.transform, false);
			probeObject.transform.localPosition = new Vector3(0f, -200f, 0f);
			probe = probeObject.AddComponent<SphereCollider>();
			probe.isTrigger = true;
			probe.radius = radius + Margin;
		}

		private void Step(float dt) {
			var h = dt / substeps;
			var last = count - 1;
			head.Begin();
			tail.Begin();
			positions[0] = head.Position(0f);
			positions[last] = tail.Position(0f);
			FindContacts(dt);

			var gravity = Physics.gravity;
			var keep = Mathf.Max(0f, 1f - Damping * h);
			for (int s = 1; s <= substeps; s++) {
				var t = s * h;
				for (int i = 1; i < last; i++) {
					previous[i] = positions[i];
					velocities[i] = Vector3.ClampMagnitude((velocities[i] + gravity * h) * keep, MaxSpeed);
					positions[i] += velocities[i] * h;
				}
				positions[0] = head.Position(t);
				positions[last] = tail.Position(t);

				SolveSegments(t, h, s % 2 == 0);
				SolveReach(h);
				SolveContacts(t, h);

				for (int i = 1; i < last; i++) {
					velocities[i] = (positions[i] - previous[i]) / h;
				}
			}

			for (int i = 0; i < count; i++) {
				if (!float.IsFinite(positions[i].x) || !float.IsFinite(positions[i].y) || !float.IsFinite(positions[i].z)) {
					Debug.LogWarning("PhysicsRope straightened after an invalid step.", this);
					Straighten();
					return;
				}
			}

			head.End(dt);
			tail.End(dt);
			ApplyContactImpulses();
			pull = head.impulse / dt;
		}

		// Keeps every segment at its rest length, sweeping from alternate ends each substep.
		private void SolveSegments(float t, float h, bool backward) {
			var segments = count - 1;
			for (int k = 0; k < segments; k++) {
				var a = backward ? segments - 1 - k : k;
				var b = a + 1;
				var along = positions[b] - positions[a];
				var length = along.magnitude;
				if (length < 1e-6f) continue;

				var n = along / length;
				var wa = InverseMassOf(a, n, t);
				var wb = InverseMassOf(b, n, t);
				if (wa + wb <= 0f) continue;

				var lambda = (length - (a == 0 ? firstRest : rest)) / (wa + wb);
				Move(a, n * lambda, t, h);
				Move(b, -n * lambda, t, h);
			}
		}

		// Keeps each free particle within its distance along the rope from the start.
		private void SolveReach(float h) {
			var origin = positions[0];
			var reach = firstRest;
			for (int i = 1; i < count - 1; i++) {
				var offset = positions[i] - origin;
				var distance = offset.magnitude;
				if (distance > reach) {
					var n = offset / distance;
					var excess = distance - reach;
					positions[i] -= n * excess;
					head.impulse += n * (excess * particleMass / h);
				}
				reach += rest;
			}
		}

		private void SolveContacts(float t, float h) {
			for (int i = 1; i < count - 1; i++) {
				for (int j = 0; j < contactCounts[i]; j++) {
					var slot = i * MaxContacts + j;
					var n = contactNormals[slot];
					var surfaceVelocity = contactVelocities[slot];
					var depth = contactOffsets[slot] + Vector3.Dot(n, surfaceVelocity) * t - Vector3.Dot(n, positions[i]);
					if (depth <= 0f) continue;

					positions[i] += n * depth;
					// Friction takes back sliding along the surface, up to friction times the push out.
					var slide = positions[i] - previous[i] - surfaceVelocity * h;
					slide -= n * Vector3.Dot(slide, n);
					var slideLength = slide.magnitude;
					if (slideLength > 1e-7f) {
						positions[i] -= slide * Mathf.Min(friction * depth / slideLength, 1f);
					}
					if (contactBodies[slot]) {
						contactImpulses[slot] -= n * (depth * particleMass / h);
					}
				}
			}
		}

		// Collects the surfaces each free particle may touch this step, as planes it must stay in front of.
		private void FindContacts(float dt) {
			var mask = Physics.DefaultRaycastLayers & ~ignoreLayers.value;
			var probeRadius = radius + Margin;
			for (int i = 1; i < count - 1; i++) {
				contactCounts[i] = 0;
				var from = positions[i];
				var to = from + velocities[i] * dt;

				var hits = Physics.OverlapSphereNonAlloc(to, probeRadius, overlaps, mask, QueryTriggerInteraction.Ignore);
				for (int j = 0; j < hits && contactCounts[i] < MaxContacts; j++) {
					var other = overlaps[j];
					if (IsAttached(other)) continue;

					var pose = other.transform;
					if (Physics.ComputePenetration(probe, to, Quaternion.identity, other, pose.position, pose.rotation, out var direction, out var depth)) {
						AddContact(i, direction, to - direction * (probeRadius - depth), other.attachedRigidbody);
					}
				}

				// A particle moving further than its radius in one step could pass straight through thin geometry.
				if (contactCounts[i] < MaxContacts && (to - from).sqrMagnitude > radius * radius
					&& Physics.Linecast(from, to, out var hit, mask, QueryTriggerInteraction.Ignore) && !IsAttached(hit.collider)) {
					AddContact(i, hit.normal, hit.point, hit.rigidbody);
				}
			}
		}

		private void AddContact(int i, Vector3 normal, Vector3 surface, Rigidbody body) {
			var slot = i * MaxContacts + contactCounts[i]++;
			contactNormals[slot] = normal;
			contactOffsets[slot] = Vector3.Dot(normal, surface) + radius;
			contactPoints[slot] = surface;
			contactVelocities[slot] = body ? body.GetPointVelocity(surface) : Vector3.zero;
			contactBodies[slot] = body && !body.isKinematic ? body : null;
			contactImpulses[slot] = Vector3.zero;
		}

		private void ApplyContactImpulses() {
			for (int i = 1; i < count - 1; i++) {
				for (int j = 0; j < contactCounts[i]; j++) {
					var slot = i * MaxContacts + j;
					if (contactBodies[slot] && contactImpulses[slot] != Vector3.zero) {
						contactBodies[slot].AddForceAtPosition(contactImpulses[slot], contactPoints[slot], ForceMode.Impulse);
					}
				}
			}
		}

		private bool IsAttached(Collider other) {
			var body = other.attachedRigidbody;
			return body && (body == head.body || body == tail.body);
		}

		private float InverseMassOf(int i, Vector3 n, float t) {
			if (i == 0) return head.InverseMass(n, t);
			if (i == count - 1) return tail.InverseMass(n, t);
			return particleInverseMass;
		}

		// Applies a positional impulse to particle i. The ends pass it on to what they are attached to.
		private void Move(int i, Vector3 p, float t, float h) {
			if (i == 0) {
				head.Push(p, t, h);
				positions[0] = head.Position(t);
			}
			else if (i == count - 1) {
				tail.Push(p, t, h);
				positions[i] = tail.Position(t);
			}
			else {
				positions[i] += p * particleInverseMass;
			}
		}

		// Pays out one link: a new particle goes in next to the start.
		private void InsertAfterStart() {
			EnsureCapacity(count + 1);
			for (int i = count; i > 1; i--) {
				positions[i] = positions[i - 1];
				previous[i] = previous[i - 1];
				velocities[i] = velocities[i - 1];
			}
			count++;

			var toward = positions[2] - positions[0];
			var gap = toward.magnitude;
			var along = gap > 1e-6f ? toward * (Mathf.Min(firstRest - rest, gap) / gap) : Vector3.zero;
			positions[1] = previous[1] = positions[0] + along;
			velocities[1] = velocities[2];
			twistOffset -= linkTwist;
		}

		// Reels in one link: the particle next to the start is taken out.
		private void RemoveAfterStart() {
			for (int i = 1; i < count - 1; i++) {
				positions[i] = positions[i + 1];
				previous[i] = previous[i + 1];
				velocities[i] = velocities[i + 1];
			}
			count--;
			twistOffset += linkTwist;
		}

		private void EnsureCapacity(int needed) {
			if (positions != null && positions.Length >= needed) return;

			var size = Mathf.Max(needed, positions == null ? 0 : positions.Length * 2);
			System.Array.Resize(ref positions, size);
			System.Array.Resize(ref previous, size);
			System.Array.Resize(ref velocities, size);
			System.Array.Resize(ref contactCounts, size);
			System.Array.Resize(ref contactNormals, size * MaxContacts);
			System.Array.Resize(ref contactPoints, size * MaxContacts);
			System.Array.Resize(ref contactVelocities, size * MaxContacts);
			System.Array.Resize(ref contactImpulses, size * MaxContacts);
			System.Array.Resize(ref contactOffsets, size * MaxContacts);
			System.Array.Resize(ref contactBodies, size * MaxContacts);
		}

		private void Straighten() {
			for (int i = 0; i < count; i++) {
				positions[i] = previous[i] = Vector3.Lerp(start.position, end.position, (float)i / (count - 1));
				velocities[i] = Vector3.zero;
			}
		}

		private void CreateTether() {
			var owner = tail.body ? tail : head;
			var other = owner == tail ? head : tail;
			if (!owner.body || head.body == tail.body) return;

			tether = owner.body.gameObject.AddComponent<ConfigurableJoint>();
			tether.autoConfigureConnectedAnchor = false;
			tether.anchor = owner.local;
			tether.connectedBody = other.body;
			tether.connectedAnchor = other.local;
			tether.xMotion = tether.yMotion = tether.zMotion = ConfigurableJointMotion.Limited;
			tether.linearLimit = new SoftJointLimit { limit = Length };
			tether.enableCollision = true;
		}

		private void UpdateVisuals() {
			if (!linkVisual || count < 2) return;

			var segments = count - 1;
			while (visuals.Count < segments) {
				visuals.Add(Instantiate(linkVisual, container.transform, false).transform);
			}

			// Each link's frame is the previous one turned just enough to follow the rope, so links never flip.
			var rotation = frame;
			for (int i = 0; i < visuals.Count; i++) {
				var visual = visuals[i];
				var shown = i < segments;
				if (visual.gameObject.activeSelf != shown) {
					visual.gameObject.SetActive(shown);
				}
				if (!shown) continue;

				var along = positions[i + 1] - positions[i];
				if (along.sqrMagnitude > 1e-10f) {
					rotation = Quaternion.FromToRotation(rotation * Vector3.forward, along) * rotation;
				}
				if (i == 0) {
					frame = rotation;
				}
				var roll = Quaternion.AngleAxis(linkTwist * i + twistOffset, Vector3.forward);
				visual.SetPositionAndRotation((positions[i] + positions[i + 1]) * 0.5f, rotation * roll);
			}
		}

		#endregion
	}
}
