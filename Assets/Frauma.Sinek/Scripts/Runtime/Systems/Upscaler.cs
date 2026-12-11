using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="Upscaler"]/*'/>
	public class Upscaler {
		private List<string> upscalerModes = new() {
			"Off", "STP"
		};

		private string currentUpscaler;
		private int quality;

		public List<string> UpscalerModes => upscalerModes;

		public string CurrentUpscaler {
			get => currentUpscaler;
			set {
				currentUpscaler = upscalerModes.Contains(value) ? value : "Off";
				ApplyRenderScale();
			}
		}

		public void SetUpscalerQuality(int i) {
			quality = i;
			ApplyRenderScale();
		}

		private void ApplyRenderScale() {
			if (UniversalRenderPipeline.asset == null)
				return;

			UniversalRenderPipeline.asset.renderScale = currentUpscaler == "STP" ? quality switch {
				0 => 0.5f,
				1 => 0.65f,
				2 => 0.8f,
				_ => 1f
			} : 1f;
		}
	}
}
