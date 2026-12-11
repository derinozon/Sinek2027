using UnityEngine;
using Frauma.Sinek;
using System;

namespace Frauma.Sinek {
	public class Rat : MonoBehaviour {

		[Serializable]
		public struct DissolveData {
			[Range(0f, 1f)] public float dissolveStart;
			[Range(0f, 1f)] public float dissolveEnd;
			[Range(0f, 1f)] public float maxDissolve;
		};

		public GameObject flyGroup;

		[SerializeField] private MeshRenderer ratSkin, ratMuscle;
		private Material ratSkinMat, ratMuscleMat;
		private FoodAffector foodAffector;

		public DissolveData ratSkinDissolve = new() {
			dissolveStart = 0f,
			dissolveEnd = 0.7f,
			maxDissolve = 0.9f
		};

		public DissolveData ratMuscleDissolve = new() {
			dissolveStart = 0.5f,
			dissolveEnd = 1f,
			maxDissolve = 0.85f
		};

		void Awake() {
			foodAffector = GetComponent<FoodAffector>();
			ratSkinMat = ratSkin.material;
			ratMuscleMat = ratMuscle.material;
		}

		void Update() {
			if (foodAffector != null) {
				float progress = foodAffector.progress;

				float skinDissolve = Mathf.InverseLerp(
					ratSkinDissolve.dissolveStart,
					ratSkinDissolve.dissolveEnd,
					progress
				) * ratSkinDissolve.maxDissolve;

				float muscleDissolve = Mathf.InverseLerp(
					ratMuscleDissolve.dissolveStart,
					ratMuscleDissolve.dissolveEnd,
					progress
				) * ratMuscleDissolve.maxDissolve;

				ratSkinMat.SetFloat("_Dissolve_Amount", skinDissolve);
				ratMuscleMat.SetFloat("_Dissolve_Amount", muscleDissolve);
			}

			if (foodAffector.progress == 1f) {
				flyGroup.SetActive(true);
			}
		}
	}
}
