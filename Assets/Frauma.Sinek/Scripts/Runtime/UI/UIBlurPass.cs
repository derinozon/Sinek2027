using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="UIBlurPass"]/*'/>
	[DisallowMultipleComponent]
	public class UIBlurPass : MonoBehaviour {
		private const int MaxLevel = 8;
		private static readonly string[] LevelNames = { "_UIBlurLevel0", "_UIBlurLevel1", "_UIBlurLevel2", "_UIBlurLevel3", "_UIBlurLevel4", "_UIBlurLevel5", "_UIBlurLevel6", "_UIBlurLevel7", "_UIBlurLevel8" };
		private static readonly int CoarseId = Shader.PropertyToID("_UIBlurCoarse");
		private static readonly int FractionId = Shader.PropertyToID("_UIBlurFraction");

		public Shader shader;
		[Range(0f, MaxLevel)] public float blur = 3.5f;

		private Material material;
		private BlurPass pass;

		void OnEnable() {
			if (shader == null)
				return;

			material = CoreUtils.CreateEngineMaterial(shader);
			pass = new BlurPass(material) {
				renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
				requiresIntermediateTexture = true
			};
			RenderPipelineManager.beginCameraRendering += Enqueue;
		}

		void OnDisable() {
			RenderPipelineManager.beginCameraRendering -= Enqueue;
			CoreUtils.Destroy(material);
			material = null;
			pass = null;
		}

		void Enqueue(ScriptableRenderContext context, Camera camera) {
			if (pass == null || camera.cameraType != CameraType.Game || blur <= 0f)
				return;

			pass.blur = blur;
			camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
		}

		private sealed class BlurPass : ScriptableRenderPass {
			private class CompositeData {
				public Material material;
				public TextureHandle fine;
				public TextureHandle coarse;
				public float fraction;
			}

			public float blur;

			private readonly Material material;
			private readonly TextureHandle[] levels = new TextureHandle[MaxLevel + 1];

			public BlurPass(Material material) {
				this.material = material;
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) {
				UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
				if (resourceData.isActiveTargetBackBuffer)
					return;

				int fine = Mathf.Min(Mathf.FloorToInt(blur), MaxLevel);
				int coarse = Mathf.Min(fine + 1, MaxLevel);

				TextureHandle source = resourceData.activeColorTexture;
				TextureDesc description = renderGraph.GetTextureDesc(source);
				description.clearBuffer = false;
				description.msaaSamples = MSAASamples.None;
				description.filterMode = FilterMode.Bilinear;
				description.wrapMode = TextureWrapMode.Clamp;

				levels[0] = source;
				for (int level = 1; level <= coarse; level++) {
					description.width = Mathf.Max(1, description.width / 2);
					description.height = Mathf.Max(1, description.height / 2);
					description.name = LevelNames[level];
					levels[level] = renderGraph.CreateTexture(description);
					renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(levels[level - 1], levels[level], material, 0), "UI Blur Downsample");
				}

				description = renderGraph.GetTextureDesc(source);
				description.name = "_UIBlurColor";
				description.clearBuffer = false;
				TextureHandle destination = renderGraph.CreateTexture(description);

				using (var builder = renderGraph.AddRasterRenderPass("UI Blur Composite", out CompositeData data)) {
					data.material = material;
					data.fine = levels[fine];
					data.coarse = levels[coarse];
					data.fraction = blur - fine;
					builder.UseTexture(data.fine);
					builder.UseTexture(data.coarse);
					builder.SetRenderAttachment(destination, 0);
					builder.SetRenderFunc(static (CompositeData d, RasterGraphContext context) => {
						d.material.SetTexture(CoarseId, d.coarse);
						d.material.SetFloat(FractionId, d.fraction);
						Blitter.BlitTexture(context.cmd, d.fine, new Vector4(1f, 1f, 0f, 0f), d.material, 1);
					});
				}

				resourceData.cameraColor = destination;
			}
		}
	}
}
