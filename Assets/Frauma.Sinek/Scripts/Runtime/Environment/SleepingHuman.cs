using UnityEngine;
using System.Collections;
using PrimeTween;

namespace Frauma.Sinek {
	public class SleepingHuman : MonoBehaviour {
		private const string EMISSIVE_MAP = "_Emissive_Map";
		private const string EMISSIVE_COLOR = "_Emissive_Color";

		[SerializeField] private bool shouldFade = true;
		[SerializeField] private bool shouldPlayFrames = true;
		[SerializeField] private Animator animator;
		[SerializeField] private AudioClip regularSnoreClip;
		[SerializeField] private AudioClip heavySnoreClip;
		[SerializeField] private GameObject staticShadowMesh;
		[SerializeField] private SkinnedMeshRenderer dynamicMesh;
		[SerializeField] private Texture[] emissiveMaps;

		private AudioSource audioSource;
		private Color adamEmissive;
		private Material adamMat;

		void Awake() {
			audioSource = GetComponent<AudioSource>();
			audioSource.PlayDelayed(3);
			if (staticShadowMesh != null) {
				staticShadowMesh.SetActive(false);
			}
			if (dynamicMesh != null) {
				adamMat = dynamicMesh.material;
				adamEmissive = (Color)adamMat.GetVector(EMISSIVE_COLOR);
				adamMat.SetVector(EMISSIVE_COLOR, new Vector4(0f, 0f, 0f, 0f));
			}
		}

		public void DrawAttention() {
			StartCoroutine(nameof(Alert));
		}

		private IEnumerator CycleTex(float duration) {
			for (int i = 0; i < emissiveMaps.Length; i++) {
				yield return new WaitForSeconds(duration/emissiveMaps.Length);
				adamMat.SetTexture(EMISSIVE_MAP, emissiveMaps[i]);
			}
		}

		public IEnumerator Alert() {

			void ChangeClip(AudioClip newClip) {
				audioSource.Stop();
				audioSource.clip = newClip;
				audioSource.Play();
			}

			adamMat.SetVector(EMISSIVE_COLOR, adamEmissive);

			animator.SetBool("isAlerted", true);
			var cachedVolume = audioSource.volume;

			ChangeClip(heavySnoreClip);
			audioSource.loop = false;
			audioSource.volume = 0.8f;

			yield return new WaitForSeconds(1f);

			if (shouldPlayFrames && emissiveMaps != null && emissiveMaps.Length > 0) {
				StartCoroutine(CycleTex(2f));
			}

			if (shouldFade) {
				Tween.Custom(1f, 0f, duration: 2f, onValueChange: newVal => {
					adamMat.SetVector(EMISSIVE_COLOR, adamEmissive * newVal);
				});
			}

			while (audioSource.isPlaying) {
				yield return null;
			}

			yield return new WaitForSeconds(1f);

			ChangeClip(regularSnoreClip);
			audioSource.volume = cachedVolume;
		}
	}
}