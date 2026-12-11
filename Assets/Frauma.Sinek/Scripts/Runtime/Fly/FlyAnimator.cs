using UnityEngine;

namespace Frauma.Sinek {
    public class FlyAnimator : MonoBehaviour {

		[SerializeField] private bool playAnimation = false;
		[SerializeField] private MeshRenderer[] meshes;
		[Range(0.1f, 1f)]
		[SerializeField] private float frameChangeRate = 0.175f;
		private int meshIndex;

		void Awake() {
			meshIndex = Random.Range(0, meshes.Length);
			foreach (var mesh in meshes) {
				mesh.enabled = false;
			}
			InvokeRepeating(nameof(ChangeFrame), Random.Range(0f, 0.25f), frameChangeRate);
		}
		
		private void ChangeFrame () {
			if (!playAnimation) {
				foreach (var mesh in meshes) {
					mesh.enabled = true;
				}
				return;
			}

			if (meshes.Length != 0) {
				meshes[meshIndex].enabled = false;
				meshIndex++;
				if (meshIndex > meshes.Length - 1) {
					meshIndex = 0;
				}
				meshes[meshIndex].enabled = true;
			}
		}
    }
}