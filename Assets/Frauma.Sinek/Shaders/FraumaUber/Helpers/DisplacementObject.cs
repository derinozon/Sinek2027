using Frauma.Core;
using UnityEngine;

namespace Frauma.Sinek {
	public class DisplacementObject : SingletonBase<DisplacementObject> {
		[SerializeField] private float radius = 0.65f;
		[SerializeField] private float falloff = 0.35f;
		[SerializeField, Range(0f, 1f)] private float strength = 1f;

		private static readonly int CenterID = Shader.PropertyToID("_Center");
		private static readonly int RadiusID = Shader.PropertyToID("_Radius");
		private static readonly int FalloffID = Shader.PropertyToID("_Falloff");
		private static readonly int StrengthID = Shader.PropertyToID("_Strength");

		void Awake() {
			SetupSingleton();
		}

		void LateUpdate() {
			Shader.SetGlobalVector(CenterID, transform.position);
			Shader.SetGlobalFloat(RadiusID, radius);
			Shader.SetGlobalFloat(FalloffID, falloff);
			Shader.SetGlobalFloat(StrengthID, strength);
		}
	}
}
