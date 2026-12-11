using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="TiltShiftFeature"]/*'/>
	public sealed class TiltShiftFeature : ScriptableRendererFeature {
		public Shader shader;

		private Material material;
		private TiltShiftPass pass;

		public override void Create() {
			if (shader == null)
				shader = Shader.Find("Hidden/Shader/TiltShift");
			if (shader == null)
				return;

			material = CoreUtils.CreateEngineMaterial(shader);
			pass = new TiltShiftPass(material) {
				renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing,
				requiresIntermediateTexture = true
			};
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) {
			if (pass == null || !renderingData.cameraData.postProcessEnabled)
				return;

			TiltShift settings = VolumeManager.instance.stack.GetComponent<TiltShift>();
			if (settings == null || !settings.IsActive())
				return;

			renderer.EnqueuePass(pass);
		}

		protected override void Dispose(bool disposing) {
			CoreUtils.Destroy(material);
			material = null;
			pass = null;
		}

		private sealed class TiltShiftPass : ScriptableRenderPass {
			private static readonly int Intensity = Shader.PropertyToID("_Intensity");
			private static readonly int Center = Shader.PropertyToID("_Center");
			private static readonly int AreaSize = Shader.PropertyToID("_AreaSize");
			private static readonly int Falloff = Shader.PropertyToID("_Falloff");
			private static readonly int BlurSize = Shader.PropertyToID("_BlurSize");
			private static readonly int Saturation = Shader.PropertyToID("_Saturation");
			private static readonly int SampleCount = Shader.PropertyToID("_SampleCount");

			private readonly Material material;

			public TiltShiftPass(Material material) {
				this.material = material;
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) {
				UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
				if (resourceData.isActiveTargetBackBuffer)
					return;

				TiltShift settings = VolumeManager.instance.stack.GetComponent<TiltShift>();
				material.SetFloat(Intensity, settings.intensity.value);
				material.SetFloat(Center, settings.center.value);
				material.SetFloat(AreaSize, settings.areaSize.value);
				material.SetFloat(Falloff, settings.falloff.value);
				material.SetFloat(BlurSize, settings.blurSize.value);
				material.SetFloat(Saturation, settings.saturation.value);
				material.SetInt(SampleCount, settings.sampleCount.value);

				TextureHandle source = resourceData.activeColorTexture;
				TextureDesc description = renderGraph.GetTextureDesc(source);
				description.name = "_TiltShiftColor";
				description.clearBuffer = false;
				TextureHandle destination = renderGraph.CreateTexture(description);

				renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0), "Tilt Shift");
				resourceData.cameraColor = destination;
			}
		}
	}
}
