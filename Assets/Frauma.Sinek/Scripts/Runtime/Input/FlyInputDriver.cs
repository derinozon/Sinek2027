using System;
using UnityEngine;

namespace Frauma.Sinek {
	public readonly struct FlyInputContext {
		public readonly Camera Camera;
		public readonly FlyCart Cart;
		public readonly Transform FlyTarget;
		public readonly float Floor;
		public readonly float Ceiling;

		public SplineManager Spline => Cart.splineManager;

		public FlyInputContext(Camera camera, FlyCart cart, Transform flyTarget, float floor, float ceiling) {
			Camera = camera;
			Cart = cart;
			FlyTarget = flyTarget;
			Floor = floor;
			Ceiling = ceiling;
		}
	}

	public readonly struct FlyInputSample {
		public readonly Vector2 Steer;

		public readonly float CursorStrength;

		public static FlyInputSample None => default;

		public FlyInputSample(Vector2 steer) : this(steer, steer.magnitude) { }

		public FlyInputSample(Vector2 steer, float cursorStrength) {
			Steer = Vector2.ClampMagnitude(steer, 1f);
			CursorStrength = Mathf.Clamp01(cursorStrength);
		}
	}

	public abstract class FlyInputDriver {

		public virtual void Initialize(in FlyInputContext ctx) { }

		public abstract FlyInputSample Read(in FlyInputContext ctx);

		public virtual bool TryGetAimPoint(in FlyInputContext ctx, out Vector3 point) {
			point = default;
			return false;
		}
	}
}
