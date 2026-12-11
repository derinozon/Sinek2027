using System.Collections.Generic;
using System.Data.Common;
using UnityEngine;

namespace Frauma.Sinek {
	[System.Serializable]
	public class GameSettings {

		public GameSettings(GameSettingsData gameData) {
			// Steam deck
			Application.targetFrameRate = 900;
			data = gameData;

			// Trigger functionality
			VSync = data.vsync;
			GraphicsQuality = data.quality;
			UpscaleQuality = data.upscaleQuality;
			GlobalVolume = data.volume;
			Profiler = data.profiler;

			InitGuiStyle();
		}

		public GameSettingsData Data => data;

		private GameSettingsData data;
		private Upscaler upscaler = new();

		public string UpscaleMode {
			get => data.upscaleMode;
			set {
				upscaler.CurrentUpscaler = value;
				data.upscaleMode = upscaler.CurrentUpscaler;
				// Always update upscale quality after mode change
				UpscaleQuality = data.upscaleQuality;
			}
		}

		public int UpscaleQuality {
			get => data.upscaleQuality;
			set {
				data.upscaleQuality = value;
				upscaler.SetUpscalerQuality(value);
			}
		}

		public int GraphicsQuality {
			get => data.quality;
			set {
				data.quality = value;
				QualitySettings.SetQualityLevel(value);
				// Always change upscaling after quality update
				UpscaleMode = data.upscaleMode;
			}
		}

		public bool VSync {
			get => data.vsync;
			set {
				data.vsync = value;
				QualitySettings.vSyncCount = value ? 1 : 0;
			}
		}

		public float GlobalVolume {
			get => data.volume;
			set {
				data.volume = value;
				AudioListener.volume = value;
			}
		}

		public bool Profiler {
			get => data.profiler; set => data.profiler = value;
		}

		public List<string> GetPossibleUpscaleModes => upscaler.UpscalerModes;

		private GUIStyle guiStyle;
		private Rect guiRect;

		public void DebugSettings() {
			if (!Profiler) return;
			
			var dlssMode = GetDLSSName(data.upscaleQuality);
			var text = $"Quality: {data.quality}\n" +
						  $"DLSS: {dlssMode}\n" +
						  $"VSync: {(data.vsync ? "On" : "Off")}\n" +
						  $"Vol: {data.volume:P0}"; // Formats as percentage

			GUI.Label(guiRect, text, guiStyle);
		}

		private void InitGuiStyle() {
			int w = Screen.width, h = Screen.height;

			guiStyle = new GUIStyle {
				alignment = TextAnchor.LowerRight,
				fontSize = h * 2 / 120,
				normal = { textColor = Color.cyan }
			};

			// Positioning at the bottom right
			guiRect = new Rect(w - 310, h - (h * 15 / 100), 300, h * 12 / 100);
		}

		private string GetDLSSName(int mode) {
			return mode switch {
				0 => "Max Performance",
				1 => "Balanced",
				2 => "Max Quality",
				3 => "Ultra Performance",
				_ => "Unknown"
			};
		}
	}

	[System.Serializable]
	public class GameSettingsData {
		
		public string upscaleMode;
		// MaximumQuality = 2,
		// Balanced = 1,
		// MaximumPerformance = 0,
		// UltraPerformance = 3,
		public int upscaleQuality;
		public bool profiler;
		public bool vsync;
		[Range(0, 4)]
		public int quality;
		[Range(0f, 1f)]
		public float volume;
	}
}