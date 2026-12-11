using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Frauma.Sinek {
	public class SceneLoader : MonoBehaviour {

		[SerializeField] private GameObject cameraObject;

		[Header("Fade Elements")]
		[SerializeField] private Image firstFadeImage;
		[SerializeField] private Image panelFadeImage;

		[Header("Demo Info")]
		[SerializeField] private GameObject pressStart;

		private void Start() {
			Cursor.visible = false;
			Cursor.lockState = CursorLockMode.Locked;
			DemoSequenceAuto();
		}

		private void DemoSequenceAuto() {
			int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;

			AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneIndex, LoadSceneMode.Single);
			loadOp.allowSceneActivation = true;
		}

		private IEnumerator DemoSequence() {
			pressStart.SetActive(false);
			int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;

			AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneIndex, LoadSceneMode.Single);
			loadOp.allowSceneActivation = false;

			while (loadOp.progress < 0.9f)
				yield return null;

			pressStart.SetActive(true);

			while (!InputSystemManager.Instance.WasFocusPressedThisFrame())
				yield return null;

			loadOp.allowSceneActivation = true;
		}
	}
}