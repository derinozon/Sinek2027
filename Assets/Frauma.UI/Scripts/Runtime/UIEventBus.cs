using UnityEngine;
using System;

namespace Frauma.UI {
	[CreateAssetMenu(fileName = "UIEventBus", menuName = "Frauma/UI/Event Bus")]
	public class UIEventBus : ScriptableObject {
		// Common Audio
		public event Action OnUIHover;
		public event Action OnUIClick;

		// Common Pause Menu
		public event Action<bool> OnPauseToggled;
		public event Action<bool> OnSettingsToggled;
		public event Action OnQuit;

		// Common Settings
		public event Action OnProfilerToggled;
		public event Action OnVSyncToggled;
		public event Action<int> OnQualityChange;
		public event Action<int> OnUpscaleModeChange;
		public event Action<int> OnUpscaleQualityChange;
		public event Action<float> OnVolumeChanged;

		public event Action OnRewind;

		// Common Audio
		public void RaiseHover() => OnUIHover?.Invoke();
		public void RaiseClick() => OnUIClick?.Invoke();

		// Common Pause Menu
		public void RaisePause(bool show) => OnPauseToggled?.Invoke(show);
		public void RaiseSettings(bool show) => OnSettingsToggled?.Invoke(show);
		public void RaiseQuit() => OnQuit?.Invoke();

		// Common Settings
		public void RaiseProfilerToggled() => OnProfilerToggled?.Invoke();
		public void RaiseVSyncToggled() => OnVSyncToggled?.Invoke();
		public void RaiseQualityChange(int index) => OnQualityChange?.Invoke(index);
		public void RaiseUpscaleModeChange(int index) => OnUpscaleModeChange?.Invoke(index);
		public void RaiseUpscaleQualityChange(int index) => OnUpscaleQualityChange?.Invoke(index);
		public void RaiseVolumeChanged(float volume) => OnVolumeChanged?.Invoke(volume);

		public void RaiseRewind() => OnRewind?.Invoke();

		public void ClearActions() {
			OnUIHover = null;
			OnUIClick = null;
			OnPauseToggled = null;
			OnSettingsToggled = null;
			OnQuit = null;
			OnProfilerToggled = null;
			OnVSyncToggled = null;
			OnQualityChange = null;
			OnUpscaleModeChange = null;
			OnUpscaleQualityChange = null;
			OnVolumeChanged = null;
			OnRewind = null;
		}
	}
}