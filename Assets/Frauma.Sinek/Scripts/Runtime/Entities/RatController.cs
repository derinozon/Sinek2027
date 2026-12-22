using UnityEngine;
using Frauma.Dev;
using Frauma.Sinek;
using System;
using System.Collections;

namespace Frauma.Sinek {
	public class RatController : MonoBehaviour {
		[Header("Motion")]
		public bool canMove = true;
		public bool canWalkBackwards = true;
		public float walkingSpeed = 0.5f;
		public float runningMultiplier = 4f;
		public float turningSpeed = 40f;

		[Header("Animation")]
		public bool fixScaleIssue = true;
		public float rotateDelta = 12f;

		public float force = 25f;
		public Rigidbody rootBody;
		public Transform rootNode;
		public Transform[] nodes;
		public Vector3 rotateAxis = Vector3.right;
		public float maxRotationAmount = 9f;
		public float targetRotationAmount;
		public float rotationAmount;
		public float rotationSmoothness = 4f;

		[Header("Blend Tree")]
		public float changeInterval = 5f;
		public int numberOfIdleStates = 3;

		private Animator animator;
		private Vector2 input;
		private bool shiftPressed;
		private Transform[] allBones;
		private Rigidbody[] allRb;

		void Awake() {
			animator = GetComponentInChildren<Animator>();
			// StartCoroutine(BlendTreeUpdate());
			allBones = rootNode.GetComponentsInChildren<Transform>();
			allRb = rootNode.GetComponentsInChildren<Rigidbody>();
			animator.enabled = false;
		}

		void Start() {
			foreach (var rb in allRb) {
				rb.Sleep();
			}
			animator.enabled = true;
		}

		void Update() {
			PollInput();
			if (canMove) {
				RatMovement();
			}
			HandleAnimator();

			var spacePressed = !DevConsole.IsOpen && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame;
			if (spacePressed) {
				animator.enabled = false;
				foreach (var rb in allRb) {
					rb.WakeUp();
					rb.AddForce(Vector3.up * force);
				}
			}
		}

		void LateUpdate() {
			RotateSpline();
			if (fixScaleIssue) {
				foreach (var bone in allBones) {
					bone.localScale = Vector3.one;
				}
			}
		}

		void OnCollisionEnter(Collision collision) {
			animator.enabled = true;		
		}

		// private IEnumerator BlendTreeUpdate() {
		// 	while (true) {
		// 		yield return new WaitForSeconds(changeInterval);
		// 		int randomState = UnityEngine.Random.Range(0, numberOfIdleStates);
		// 		animator.SetFloat("IdleState", randomState);
		// 		Debug.Log(randomState);
		// 	}
		// }

		// public class HandleStateTransitionDelay : CustomYieldInstruction {
		// 	public override bool keepWaiting => false;
		// }

		private void PollInput() {
			input = InputSystemManager.Instance.Move?.ReadValue<Vector2>() ?? Vector2.zero;
			shiftPressed = !DevConsole.IsOpen && UnityEngine.InputSystem.Keyboard.current.shiftKey.isPressed;
		}

		private void HandleAnimator() {
			animator.SetBool("Walk", canWalkBackwards ? input != Vector2.zero : input.y > 0 || input.x != 0);
			animator.SetBool("Run", shiftPressed);

			if (input.y < 0 && canWalkBackwards) {
				animator.SetFloat("WalkSpeed", -1f);
			}
			if (input.y > 0) {
				animator.SetFloat("WalkSpeed", 1f);
			}
		}

		private void RatMovement() {
			// Compute rotation amount
			var differentSign = Mathf.Sign(targetRotationAmount) != Mathf.Sign(input.x);
			if (input.x == 0f || differentSign) {
				targetRotationAmount = 0f;
			}
			targetRotationAmount += input.x * Time.deltaTime * rotateDelta;
			targetRotationAmount = Mathf.Clamp(targetRotationAmount, -maxRotationAmount, maxRotationAmount);
			rotationAmount = Mathf.Lerp(rotationAmount, targetRotationAmount, Time.deltaTime * rotationSmoothness);

			// Calculate movement
			var speed = transform.forward * input.y * walkingSpeed * Time.deltaTime * (shiftPressed ? runningMultiplier : 1f);
			var rotSpeed = input.x * Time.deltaTime * turningSpeed * (shiftPressed ? runningMultiplier : 1f);

			// Modify transform
			transform.Rotate(Vector3.up, rotSpeed);
			if (canWalkBackwards) {
				if (input.y != 0f) {
					transform.Translate(speed, Space.World);
				}
			}
			else {
				if (input.y > 0f) {
					transform.Translate(speed, Space.World);
				}
			}
		}

		private void RotateSpline() {
			for (int i = 0; i < nodes.Length; i++) {
				nodes[i].Rotate(rotateAxis, rotationAmount);
			}
		}
	}
}
