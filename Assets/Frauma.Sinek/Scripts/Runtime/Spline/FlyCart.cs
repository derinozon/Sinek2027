using UnityEngine;
using Frauma.Core;

namespace Frauma.Sinek {
	public class FlyCart : SplineFollower {

		[Header("Fly Target Leash")]
		[Tooltip("Transform the cart is tethered to. Leave empty to run unleashed.")]
		[SerializeField] private Transform flyTarget;
		[Tooltip("How far, in normalized spline units, the cart may drift from the fly target.")]
		[SerializeField, Range(0.0001f, 0.1f)] private float maxDiff = 0.05f;

		[Header("Secondary Spline")]
		[Tooltip("Optional second spline (e.g. a closed ceiling loop) the cart blends onto as the target nears it. Leave empty to disable.")]
		[SerializeField] private SplineManager secondarySpline;
		[Tooltip("Distance (world units) from the target to the secondary spline at which the blend starts.")]
		[SerializeField] private float enterDistance = 0.4f;
		[Tooltip("Distance (world units) at which the cart is fully on the secondary spline.")]
		[SerializeField] private float fullDistance = 0.1f;
		[Tooltip("Seconds for the blend weight to catch up to its target. Higher is smoother/slower.")]
		[SerializeField] private float blendSmoothTime = 0.25f;

		private float secondaryPosition;
		private float blend;
		private float loopHeight;

		// Altitude the player is aiming for, fed by the controller. Drives the blend trigger.
		public float TargetAltitude { get; set; }

		// 0 on the main spline, 1 fully on the secondary spline.
		public float Blend => blend;

		// World-space height of the secondary spline at the cart's current loop position.
		public float LoopHeight => loopHeight;

		private bool HasSecondary => secondarySpline != null;

		// Hand steering authority to the loop as we blend onto it: the main spline freezes at full blend.
		protected override float MoveStep => HasSecondary ? moveSpeed * (1f - blend) : moveSpeed;

		protected override float ConstrainSplinePosition(float from, float to) {
			to = base.ConstrainSplinePosition(from, to);
			// Release the main-spline leash once we are mostly on the loop, so circling it is not
			// dragged back toward wherever the target projects onto the main spline.
			if (!flyTarget || blend > 0.5f) return to;

			var targetPos = splineManager.GetNearestPositionInSpline(flyTarget.position);
			var diff = targetPos - to;

			if (Mathf.Abs(diff) > maxDiff) {
				return diff > 0 ? targetPos - maxDiff : targetPos + maxDiff;
			}
			return to;
		}

		protected override void PlaceOnSpline(Transform t, float pos) {
			if (!HasSecondary) {
				base.PlaceOnSpline(t, pos);
				return;
			}

			Vector3 mainPos = splineManager.EvaluatePosition(pos);

			// Where the swarm is trying to be: the main spline point at the player's chosen altitude.
			Vector3 probe = new Vector3(mainPos.x, TargetAltitude, mainPos.z);
			float nearest = secondarySpline.GetNearestPositionInSpline(probe);
			Vector3 nearestPos = secondarySpline.EvaluatePosition(nearest);

			float dist = Vector3.Distance(probe, nearestPos);
			float targetBlend = Mathf.InverseLerp(enterDistance, fullDistance, dist);
			targetBlend = targetBlend * targetBlend * (3f - 2f * targetBlend); // smoothstep

			float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(blendSmoothTime, 0.0001f));
			blend = Mathf.Lerp(blend, targetBlend, k);

			// Advance along the loop, but leash back to the entry point while the blend is weak so
			// there is no jump when the cart takes hold of the loop.
			float advanced = secondarySpline.AdvanceSplinePosition(secondaryPosition, moveSpeed);
			float leashDelta = secondarySpline.SplineDelta(advanced, nearest);
			secondaryPosition = secondarySpline.NormalizeSplinePosition(advanced + leashDelta * (1f - blend));

			Vector3 loopPos = secondarySpline.EvaluatePosition(secondaryPosition);
			loopHeight = loopPos.y;

			t.position = Vector3.Lerp(mainPos, loopPos, blend);

			Quaternion mainRot = Rotation(splineManager.EvaluateTangent(pos), t.rotation);
			if (blend > 0.0001f) {
				Quaternion loopRot = Rotation(secondarySpline.EvaluateTangent(secondaryPosition), mainRot);
				t.rotation = Quaternion.Slerp(mainRot, loopRot, blend);
			}
			else {
				t.rotation = mainRot;
			}
		}

		private static Quaternion Rotation(Vector3 tangent, Quaternion fallback) {
			return tangent != Vector3.zero ? Quaternion.LookRotation(tangent.normalized, Vector3.up) : fallback;
		}

		private void OnDrawGizmosSelected() => FraumaDebug.DrawCube(transform);
	}
}
