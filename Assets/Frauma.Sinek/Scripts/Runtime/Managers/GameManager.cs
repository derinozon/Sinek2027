using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using Frauma.Core;
using Frauma.Dev;
using Frauma.Swarm;
using UnityEngine.InputSystem;

namespace Frauma.Sinek {
	public class GameManager : SingletonBase<GameManager> {
		public Action<bool> OnPause;
		public Action<int> OnLevelLoaded;
		[HideInInspector] public GameSettings gameSettings;
		[SerializeField] private TextAsset gameSettingsJson;

		[Header("Debug")]
		[SerializeField] private bool hideCursor;
		public bool HideCursor { get => hideCursor; set { hideCursor = value; UpdateCursorState(); } }
		private Hardware hardware;

		#region Monobehaviour Methods

		void Awake() {
			SetupSingleton();
			hardware = new();
			hardware.SetToNativeFullscreen();
			SetupDelegates();
			UpdateCursorState();

			LoadGameSettings();
		}

		void Start() {
			SetProfiler(gameSettings.Profiler);
		}

		void OnValidate() => UpdateCursorState();

		void OnGUI() {
			gameSettings.DebugSettings();
		}

		#endregion

		#region Public Methods

		public void SetProfiler(bool b) {
			var profiler = RuntimeProfiler.Instance;

			if (profiler)
				profiler.enabled = b;
			gameSettings.Profiler = b;
		}

		public void LoadSceneBlocking(int sceneID) {
			// For the exhibition
			SaveGameSettings();

			SceneManager.LoadScene(sceneID);
			OnLevelLoaded?.Invoke(sceneID);
		}

		public IEnumerator LoadScene(int sceneID) {
			AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneID);
			Application.backgroundLoadingPriority = ThreadPriority.Low;

			while (!asyncLoad.isDone) {
				yield return null;
			}
			OnLevelLoaded?.Invoke(sceneID);
		}

		public void QuitGame() {
			SaveGameSettings();
			Application.Quit();
		}

		#endregion

		#region Private Methods

		private void SaveGameSettings() {
			SaveManager.SaveGameSettings(gameSettings.Data);
		}

		private void LoadGameSettings() {
			var data = SaveManager.LoadGameSettings();
			if (data == null) {
				data = JsonUtility.FromJson<GameSettingsData>(gameSettingsJson.text);
			}
			gameSettings = new GameSettings(data);
		}

		private void SetupDelegates() {
			OnPause += (paused) => TogglePause(paused);
		}

		private void TogglePause(bool paused) {
			var allAudioSources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
			var allVideoPlayers = FindObjectsByType<VideoPlayer>(FindObjectsInactive.Include);
			var allFlies = FindObjectsByType<Fly>(FindObjectsInactive.Include);

			if (paused) {
				foreach (var item in allAudioSources) {
					item.Pause();
				}
				foreach (var item in allVideoPlayers) {
					item.Pause();
				}
				foreach (var item in allFlies) {
					item.active = false;
				}
			}
			else {
				foreach (var item in allAudioSources) {
					item.UnPause();
				}
				foreach (var item in allVideoPlayers) {
					item.Play();
				}
				foreach (var item in allFlies) {
					item.active = true;
				}
			}
		}

		private void UpdateCursorState() => Cursor.visible = !hideCursor;
		#endregion
	}
}