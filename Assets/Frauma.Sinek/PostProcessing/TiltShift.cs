using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="TiltShift"]/*'/>
	[Serializable, VolumeComponentMenu("Post-processing/Custom/Tilt Shift")]
	[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
	public sealed class TiltShift : VolumeComponent, IPostProcessComponent {
		[Tooltip("Overall strength of the blur applied outside the focus band.")]
		public ClampedFloatParameter intensity = new(0f, 0f, 1f);

		[Tooltip("Vertical screen position of the in-focus band (0 = bottom, 1 = top).")]
		public ClampedFloatParameter center = new(0.5f, 0f, 1f);

		[Tooltip("Half-height of the fully sharp band, in normalized screen space.")]
		public ClampedFloatParameter areaSize = new(0.2f, 0f, 0.5f);

		[Tooltip("How quickly focus falls off to full blur past the band edge.")]
		public ClampedFloatParameter falloff = new(0.2f, 0.001f, 0.5f);

		[Tooltip("Blur radius in normalized screen height. Larger = softer.")]
		public ClampedFloatParameter blurSize = new(0.01f, 0f, 0.05f);

		[Tooltip("Extra saturation in blurred areas to sell the miniature look.")]
		public ClampedFloatParameter saturation = new(0f, 0f, 1f);

		[Tooltip("Number of blur samples. Higher = smoother bokeh but more expensive.")]
		public ClampedIntParameter sampleCount = new(16, 4, 64);

		public bool IsActive() => intensity.value > 0f;
	}
}
