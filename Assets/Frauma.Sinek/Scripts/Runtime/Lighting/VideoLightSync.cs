using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace Frauma.Sinek {
	public class VideoLightSync : MonoBehaviour {
		[SerializeField] private VideoPlayer videoPlayer;
		[SerializeField] private Light pointLight;
		[SerializeField] private ColorData lightColorData;

		private List<Color32> frameColors;

		void Awake() {
			if (lightColorData != null)
				frameColors = lightColorData.colors;
			else
				Debug.LogError("No LightColorData asset assigned!");
		}

		void Update() {
			if (videoPlayer.isPlaying && frameColors != null && frameColors.Count > 0) {
				int cf = (int)videoPlayer.frame;
				if (cf >= 0 && cf < frameColors.Count) {
					var color = frameColors[cf];
					pointLight.color = new Color(color.r / 255f, color.g / 255f, color.b / 255f);
				}
			}
		}
	}
}
