using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections;
using Frauma.Core;
using Frauma.UI;
using PrimeTween;

namespace Frauma.Sinek {

	public class UIManager : SingletonBase<UIManager> {

		public bool isMainMenu = false;
		public bool fadeOutOnAwake = true;
		public UIEventBus eventBus;

		[Header("Effects")]
		public GameObject blurPass;
		public Image fader;
		public UIHint hint;

		[Header("UI SFX")]
		public AudioSource uiAudio;
		[SerializeField][Range(0, 1)] private float sfxVolume = 0.3f;
		[SerializeField] private AudioClip hoverSfx;
		[SerializeField] private AudioClip clickSfx;

		[Header("Main Menu Fields")]
		public GameObject mainMenu;
		[SerializeField] private AnimationCurve fadeOutCurve;
		[SerializeField][Range(0, 1)] private float menuFadeOutDuration = 0.7f;

		[Header("Settings Menu Fields")]
		public GameObject settingsMenu;
		public GameObject settingsFirstElement;

		[SerializeField] private ToggleSlide profilerToggle, vsyncToggle;
		[SerializeField] private UICarrousel upscalingModeCarrousel;
		[SerializeField] private UICarrousel upscalingQualityCarrousel;
		[SerializeField] private UICarrousel qualityCarrousel;
		[SerializeField] private Slider sfxSlider;

		[Header("Pause Menu Fields")]
		public GameObject pauseMenuFirstElement;
		public GameObject pauseMenu;

		[Header("End Screen Fields")]
		public GameObject endScreen;

		[HideInInspector] public EventSystem eventSystem;
		private StateMachine stateMachine;
		private GameManager gm;

		// State intreractions
		[HideInInspector] public bool shouldPause = false;
		[HideInInspector] public bool shouldShowSettings = false;
		[HideInInspector] public bool shouldShowEndScreen = false;
		#region MonoBehaviour

		void Awake() {
			SetupSingleton();
			// DontDestroyOnLoad(gameObject);

			SubscribeToEvents();
			eventSystem = GetComponentInChildren<EventSystem>(true);

			if (fadeOutOnAwake) {
				fader.color = new Color(0f, 0f, 0f, 1f);
				FadeMaskable(fader, 2.5f);
			}

			hint.Initialize();
		}

		void Start() {
			SetupStateMachine();
			gm = GameManager.Instance;

			// Setup Pause
			gm.OnPause += paused => {

				if (paused) {
					Time.timeScale = 0f;
				}
				else {
					Time.timeScale = 1f;
				}

				Cursor.visible = paused;
				if (!paused) {
					Cursor.lockState = CursorLockMode.Locked;
				}
				else {
					Cursor.lockState = CursorLockMode.None;
				}
			};

			sfxSlider.onValueChanged.AddListener(SetGlobalVolume);
			upscalingModeCarrousel.OnValueChange.AddListener((int i) => {
				upscalingQualityCarrousel.transform.parent.gameObject.SetActive(i != 0 && i != upscalingModeCarrousel.Options.Count-1);
			});

			if (isMainMenu) {
				CameraManager.Instance.ToggleCameraShake(false);
			}
		}

		void Update() => stateMachine.Update();

		void OnDestroy() {
			if (eventBus != null) eventBus.ClearActions();
		}

		#endregion

		#region Public Methods

		public void ShowEndScreen() {
			IEnumerator EndGameOnInput() {
				while (!InputSystemManager.Instance.WasFocusPressedThisFrame()) {
					yield return null;
				}
				Rewind();
			}
			foreach (var gfx in endScreen.GetComponentsInChildren<MaskableGraphic>()) {
				FadeMaskable(gfx, 1.5f);
			}
			StartCoroutine(EndGameOnInput());
		}

		public void Rewind() {
			shouldPause = false;
			shouldShowSettings = false;
			shouldShowEndScreen = false;

			eventBus.ClearActions();
			StopAllCoroutines();
			Tween.StopAll();
			LevelManager.Instance.levelData.Reset();
			gm.LoadSceneBlocking(0);
			// SubscribeToEvents();
		}

		public void UpdateSettingsElementsValues() {
			var settings = gm.gameSettings;

			profilerToggle.IsActive = settings.Profiler;
			profilerToggle.RefreshAndAnimate();

			vsyncToggle.IsActive = settings.VSync;
			vsyncToggle.RefreshAndAnimate();

			upscalingModeCarrousel.Options = settings.GetPossibleUpscaleModes;
			upscalingModeCarrousel.StartValue = upscalingModeCarrousel.Options.IndexOf(settings.UpscaleMode);
			upscalingModeCarrousel.RefreshValue(upscalingModeCarrousel.StartValue);

			upscalingQualityCarrousel.StartValue = settings.UpscaleQuality;
			upscalingQualityCarrousel.RefreshValue(settings.UpscaleQuality);

			qualityCarrousel.StartValue = settings.GraphicsQuality;
			qualityCarrousel.RefreshValue(settings.GraphicsQuality);

			sfxSlider.SetValueWithoutNotify(settings.GlobalVolume);
		}

		// Runtime Settings Functions
		public void ToggleProfiler(bool b) => gm.SetProfiler(b);
		public void ToggleVsync(bool b) => gm.gameSettings.VSync = b;
		public void UpscaleModeChange(int i) => gm.gameSettings.UpscaleMode = upscalingModeCarrousel.Options[i];
		// -1 for Off setting
		public void SetGlobalVolume(float f) => gm.gameSettings.GlobalVolume = f;

		public void ButtonHoverSfx() => uiAudio.PlayOneShot(hoverSfx, sfxVolume);
		public void ButtonClickSfx() => uiAudio.PlayOneShot(clickSfx, sfxVolume);

		public void SetBlurPass(bool b) => blurPass.SetActive(b);
		public void SetShouldPause(bool b) => shouldPause = b;
		public void SetShouldShowSettings(bool b) => shouldShowSettings = b;
		public void SetShouldShowEndScreen(bool b) => shouldShowEndScreen = b;

		public void Play() {
			Cursor.visible = false;
			Cursor.lockState = CursorLockMode.Locked;

			foreach (var btn in mainMenu.GetComponentsInChildren<Button>()) {
				btn.enabled = false;
			}

			StartCoroutine(nameof(FadeOutMenu));
		}

		public void QuitGame() => GameManager.Instance.QuitGame();

		

		public void FadeMaskable(MaskableGraphic gfx, float duration) {
			float targetAlpha = gfx.color.a > 0 ? 0f : 1f;
			Tween.Alpha(gfx, targetAlpha, duration, Ease.InOutSine);
		}

		#endregion

		#region Private Methods

		private void SubscribeToEvents() {
			if (eventBus == null) return;

			// Common Audio
			eventBus.OnUIHover += ButtonHoverSfx;
			eventBus.OnUIClick += ButtonClickSfx;

			// Common Pause Menu
			eventBus.OnPauseToggled += SetShouldPause;
			eventBus.OnSettingsToggled += SetShouldShowSettings;
			eventBus.OnQuit += QuitGame;

			// Common Settings      
			eventBus.OnProfilerToggled += () => ToggleProfiler(!gm.gameSettings.Profiler);
			eventBus.OnVSyncToggled += () => ToggleVsync(!gm.gameSettings.VSync);
			eventBus.OnQualityChange += (int i) => gm.gameSettings.GraphicsQuality = i;
			eventBus.OnUpscaleModeChange += UpscaleModeChange;
			eventBus.OnUpscaleQualityChange += (int i) => gm.gameSettings.UpscaleQuality = i;
			eventBus.OnVolumeChanged += SetGlobalVolume;

			// Others
			eventBus.OnRewind += Rewind;
		}

		

		private void SetupStateMachine() {
			stateMachine = new StateMachine();
			var gameplay = new GameplayState(this);
			var pause = new PauseState(this);
			var settings = new SettingsState(this);
			var menu = new MenuState(this);
			var endScreen = new EndScreenState(this);

			stateMachine.AddTransition(gameplay, pause, new FuncPredicate(() => !isMainMenu && shouldPause));
			stateMachine.AddTransition(pause, gameplay, new FuncPredicate(() => !isMainMenu && !shouldPause));
			stateMachine.AddTransition(pause, settings, new FuncPredicate(() => !isMainMenu && shouldShowSettings));
			stateMachine.AddTransition(settings, pause, new FuncPredicate(() => !isMainMenu && !shouldShowSettings));

			stateMachine.AddTransition(menu, gameplay, new FuncPredicate(() => !isMainMenu));
			stateMachine.AddTransition(menu, settings, new FuncPredicate(() => shouldShowSettings));
			stateMachine.AddTransition(settings, menu, new FuncPredicate(() => !shouldShowSettings && isMainMenu));

			stateMachine.AddAnyTransition(endScreen, new FuncPredicate(() => shouldShowEndScreen));
			stateMachine.AddTransition(endScreen, gameplay, new FuncPredicate(() => !shouldShowEndScreen));

			if (isMainMenu) {
				stateMachine.SetState(menu);
			}
			else {
				stateMachine.SetState(gameplay);
			}
		}

		private IEnumerator FadeOutMenu() {
			var textsToFade = mainMenu.GetComponentsInChildren<TMP_Text>();
			float elapsedTime = 0f;
			Color[] startColors = new Color[textsToFade.Length];

			// Store initial colors
			for (int i = 0; i < textsToFade.Length; i++) {
				startColors[i] = textsToFade[i].color;
			}

			while (elapsedTime < menuFadeOutDuration) {
				float curveProgress = fadeOutCurve.Evaluate(elapsedTime / menuFadeOutDuration);

				for (int i = 0; i < textsToFade.Length; i++) {
					// Lerp each text's alpha individually
					float newAlpha = Mathf.Lerp(startColors[i].a, 0f, curveProgress);
					textsToFade[i].color = new Color(
						startColors[i].r,
						startColors[i].g,
						startColors[i].b,
						newAlpha
					);
				}

				elapsedTime += Time.deltaTime;
				yield return null;
			}

			isMainMenu = false;
			CameraManager.Instance.ToggleCameraShake(true);
		}

		#endregion
	}
}