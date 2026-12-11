using System.Collections;
using System.IO;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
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

		[Header("Shader Warm-up")]
		/// <include file='Docs/docs.xml' path='docs/member[@name="SceneLoader.shaderCollection"]/*'/>
		[SerializeField] private GraphicsStateCollection shaderCollection;
		/// <include file='Docs/docs.xml' path='docs/member[@name="SceneLoader.recordShaders"]/*'/>
		[SerializeField] private bool recordShaders;

		private void Start() {
			Cursor.visible = false;
			Cursor.lockState = CursorLockMode.Locked;
			if (recordShaders)
				StartShaderRecording();
			StartCoroutine(DemoSequenceAuto());
		}

		private IEnumerator DemoSequenceAuto() {
			int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;

			AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneIndex, LoadSceneMode.Single);
			loadOp.allowSceneActivation = false;

			if (shaderCollection != null && !Application.isEditor) {
				JobHandle warmUp = shaderCollection.WarmUp(default);
				while (!warmUp.IsCompleted)
					yield return null;
				warmUp.Complete();
			}

			loadOp.allowSceneActivation = true;
		}

		private static void StartShaderRecording() {
			if (Application.isEditor || !Debug.isDebugBuild)
				return;

			GraphicsStateCollection trace = new GraphicsStateCollection();
			trace.hideFlags = HideFlags.DontUnloadUnusedAsset;
			if (!trace.BeginTrace())
				return;

			void Save() {
				Application.quitting -= Save;
				trace.EndTrace();
				string path = Path.Combine(Application.persistentDataPath, "ShaderCollection.graphicsstate");
				if (trace.SaveToFile(path))
					Debug.Log("Saved shader recording to " + path);
				else
					Debug.LogWarning("Could not save shader recording to " + path);
			}

			Application.quitting += Save;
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