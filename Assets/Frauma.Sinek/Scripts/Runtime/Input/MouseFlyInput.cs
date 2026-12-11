using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="MouseFlyInput"]/*'/>
	public sealed class MouseFlyInput : FlyInputDriver {

		private readonly FlyInputSettings.MouseSettings settings;

		private Vector2 cursor;
		private Vector3 aimPoint;
		private float aimSplinePos;
		private float aimHeight;
		private bool hasAim;

		private Vector3 posePosition;
		private Quaternion poseRotation;
		private bool hasPose;

		public MouseFlyInput(FlyInputSettings.MouseSettings settings) {
			this.settings = settings;
		}

		public override void Initialize(in FlyInputContext ctx) {
			var screen = ctx.Camera.WorldToScreenPoint(ctx.FlyTarget.position);
			cursor = screen.z > 0f
				? new Vector2(screen.x, screen.y)
				: new Vector2(Screen.width, Screen.height) * 0.5f;

			aimSplinePos = ctx.Cart.SplinePosition;
			aimHeight = ctx.FlyTarget.position.y;
			aimPoint = ctx.FlyTarget.position;
			hasAim = true;
			hasPose = false;
		}

		public override FlyInputSample Read(in FlyInputContext ctx) {
			if (!hasAim) {
				Initialize(ctx);
			}

			var cam = ctx.Camera;
			UpdateAimPose(cam);
			MoveCursor();

			if (ctx.Spline.Raycast(AimRay(cam), out var splinePos, out var hit)) {
				aimSplinePos = splinePos;
				aimHeight = Mathf.Clamp(hit.y, ctx.Floor, ctx.Ceiling);
				aimPoint = new Vector3(hit.x, aimHeight, hit.z);
			}
			// No hit means the cursor is off the end of the level. Hold the last aim rather than
			// snapping, so running the cursor past the end just parks the swarm at the end.

			var spline = ctx.Spline;
			var lead = spline.SplineDelta(ctx.Cart.SplinePosition, aimSplinePos) * spline.SplineLength;
			var climb = aimHeight - ctx.FlyTarget.position.y;

			return new FlyInputSample(new Vector2(Response(lead), Response(climb)));
		}

		public override bool TryGetAimPoint(in FlyInputContext ctx, out Vector3 point) {
			point = aimPoint;
			return hasAim;
		}

		private void MoveCursor() {
			cursor += InputSystemManager.Instance.PointerDelta * settings.sensitivity;

			var margin = (1f - settings.cursorBounds) * 0.5f;
			cursor.x = Mathf.Clamp(cursor.x, Screen.width * margin, Screen.width * (1f - margin));
			cursor.y = Mathf.Clamp(cursor.y, Screen.height * margin, Screen.height * (1f - margin));
		}

		private void UpdateAimPose(Camera cam) {
			var t = cam.transform;

			if (!hasPose || settings.shakeRejection <= 0f) {
				posePosition = t.position;
				poseRotation = t.rotation;
				hasPose = true;
				return;
			}

			var k = 1f - Mathf.Exp(-Time.deltaTime / settings.shakeRejection);
			posePosition = Vector3.Lerp(posePosition, t.position, k);
			poseRotation = Quaternion.Slerp(poseRotation, t.rotation, k);
		}

		private Ray AimRay(Camera cam) {
			var ray = cam.ScreenPointToRay(cursor);
			var localDirection = Quaternion.Inverse(cam.transform.rotation) * ray.direction;
			return new Ray(posePosition, poseRotation * localDirection);
		}

		private float Response(float error) {
			var magnitude = Mathf.Abs(error);
			if (magnitude <= settings.deadZone) return 0f;

			return Mathf.Sign(error) * Mathf.Clamp01(
				(magnitude - settings.deadZone) / Mathf.Max(settings.responseRange - settings.deadZone, 0.0001f));
		}
	}
}
