Shader "Frauma/Painterly Lit"
{
	Properties
	{
		// Specular vs Metallic workflow
		_WorkflowMode("WorkflowMode", Float) = 1.0

		[MainTexture] _BaseMap("Albedo", 2D) = "white" {}
		[MainColor] _BaseColor("Color", Color) = (1,1,1,1)

		[NoScaleOffset] _StrokeMap("Stroke Map", 2D) = "grey" {}
		_StrokeSize("Stroke Map Size (m)", Range(0.05, 5.0)) = 0.8
		_StrokeRelief("Paint Relief", Range(0.0, 1.5)) = 0.5
		_StrokeTint("Brightness Variation", Range(0.0, 0.5)) = 0.12
		_StrokeRedrawRate("Redraws Per Second", Range(0.0, 12.0)) = 0

		_EdgeErosion("Rim Erosion (m)", Range(0.0, 0.3)) = 0.05
		_EdgeOverhang("Overhang (m)", Range(0.0, 0.2)) = 0.03
		_EdgeFlecks("Loose Flecks", Range(0.0, 1.0)) = 0.5
		_EdgeTint("Outline Tint", Color) = (1,1,1,1)
		_ShadowErosion("Shadow Erosion (m)", Range(0.0, 0.3)) = 0.08

		_SketchAmount("Sketch Lines", Range(0.0, 1.0)) = 0.6
		_SketchOffset("Sketch Line Offset (m)", Range(0.0, 0.2)) = 0.04
		_SketchWidth("Sketch Line Width (m)", Range(0.0005, 0.02)) = 0.002
		_SketchColor("Sketch Line Tint", Color) = (1,1,1,1)

		_Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

		_Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
		_SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

		_Metallic("Metallic", Range(0.0, 1.0)) = 0.0
		_MetallicGlossMap("Metallic", 2D) = "white" {}

		_SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
		_SpecGlossMap("Specular", 2D) = "white" {}

		[ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
		[ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
		[ToggleOff] _ScreenSpaceReflections("Screen Space Reflections", Float) = 1.0
		[ToggleUI] _ScreenSpaceReflectionsContributeTransparent("Screen Space Reflections Contribute Transparent", Float) = 1.0

		_BumpScale("Scale", Float) = 1.0
		_BumpMap("Normal Map", 2D) = "bump" {}

		_OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
		_OcclusionMap("Occlusion", 2D) = "white" {}

		[HDR] _EmissionColor("Color", Color) = (0,0,0)
		_EmissionMap("Emission", 2D) = "white" {}

		// SRP batching compatibility for Clear Coat (Not used in Lit)
		[HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
		[HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

		// Blending state
		_Surface("__surface", Float) = 0.0
		_Blend("__blend", Float) = 0.0
		_ReceiveFog("__receiveFog", Float) = 1.0
		_Cull("__cull", Float) = 2.0
		[ToggleUI] _AlphaClip("__clip", Float) = 0.0
		[HideInInspector] _SrcBlend("__src", Float) = 1.0
		[HideInInspector] _DstBlend("__dst", Float) = 0.0
		[HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
		[HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
		[HideInInspector] _ZWrite("__zw", Float) = 1.0
		[HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
		[HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
		[HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
		[HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0

		[ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
		// Editmode props
		_QueueOffset("Queue offset", Float) = 0.0

		// ObsoleteProperties
		[HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
		[HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
		[HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
		[HideInInspector] _Glossiness("Smoothness", Float) = 0.0
		[HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0

		[HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
	}

	SubShader
	{
		// Universal Pipeline tag is required. If Universal render pipeline is not set in the graphics settings
		// this Subshader will fail. One can add a subshader below or fallback to Standard built-in to make this
		// material work with both Universal Render Pipeline and Builtin Unity Pipeline
		Tags
		{
			"RenderType" = "Opaque"
			"RenderPipeline" = "UniversalPipeline"
			"UniversalMaterialType" = "Lit"
			"IgnoreProjector" = "True"
		}
		LOD 300

		Pass
		{
			// Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
			// no LightMode tag are also rendered by Universal Render Pipeline
			Name "ForwardLit"
			Tags
			{
				"LightMode" = "UniversalForward"
			}

			// -------------------------------------
			// Render State Commands
			Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
			ZWrite[_ZWrite]
			Cull[_Cull]
			AlphaToMask[_AlphaToMask]

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex LitPassVertex
			#pragma fragment PainterlyLitFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _NORMALMAP
			#pragma shader_feature_local _RECEIVE_SHADOWS_OFF
			#pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
			#pragma shader_feature_local_fragment _ALPHATEST_ON
			#pragma shader_feature_local_fragment _ _ALPHAPREMULTIPLY_ON _ALPHAMODULATE_ON
			#pragma shader_feature_local_fragment _EMISSION
			#pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
			#pragma shader_feature_local_fragment _OCCLUSIONMAP
			#pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
			#pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
			#pragma shader_feature_local_fragment _SCREENSPACEREFLECTIONS_OFF
			#pragma shader_feature_local_fragment _SPECULAR_SETUP

			// -------------------------------------
			// Universal Pipeline keywords
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
			#pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
			#pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
			#pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
			#pragma multi_compile_fragment _ _LIGHT_COOKIES
			#pragma multi_compile_fragment _ _VOLUMETRIC_FOG
			#pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
			#pragma shader_feature_local_fragment _TRANSPARENT_RECEIVE_FOG
			#pragma multi_compile _ _LIGHT_LAYERS
			#pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ _EXPOSURE
			#include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

			// -------------------------------------
			// Unity defined keywords
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DYNAMICLIGHTMAP_ON
			#pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
			#pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
			#pragma multi_compile _ USE_LEGACY_LIGHTMAPS
			#pragma multi_compile _ LOD_FADE_CROSSFADE
			#pragma multi_compile_fragment _ DEBUG_DISPLAY
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing
			#pragma instancing_options renderinglayer

			#include "PainterlyLitPass.hlsl"
			ENDHLSL
		}

		// Brush strokes, flecks and sketch lines past the outline
		Pass
		{
			// Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
			// no LightMode tag are also rendered by Universal Render Pipeline
			Name "Strokes"
			Tags
			{
				"LightMode" = "UniversalForwardOnly"
			}

			// -------------------------------------
			// Render State Commands
			ZWrite On
			Cull Off

			HLSLPROGRAM
			#pragma target 5.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex LitPassVertex
			#pragma geometry StrokeGeometry
			#pragma fragment StrokeLitFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _NORMALMAP
			#pragma shader_feature_local _RECEIVE_SHADOWS_OFF
			#pragma shader_feature_local_fragment _ALPHATEST_ON
			#pragma shader_feature_local_fragment _EMISSION
			#pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
			#pragma shader_feature_local_fragment _OCCLUSIONMAP
			#pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
			#pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
			#pragma shader_feature_local_fragment _SCREENSPACEREFLECTIONS_OFF
			#pragma shader_feature_local_fragment _SPECULAR_SETUP

			// -------------------------------------
			// Universal Pipeline keywords
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
			#pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
			#pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
			#pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
			#pragma multi_compile_fragment _ _LIGHT_COOKIES
			#pragma multi_compile_fragment _ _VOLUMETRIC_FOG
			#pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
			#pragma multi_compile _ _LIGHT_LAYERS
			#pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ _EXPOSURE
			#include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

			// -------------------------------------
			// Unity defined keywords
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DYNAMICLIGHTMAP_ON
			#pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
			#pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
			#pragma multi_compile _ USE_LEGACY_LIGHTMAPS
			#pragma multi_compile _ LOD_FADE_CROSSFADE
			#pragma multi_compile_fragment _ DEBUG_DISPLAY
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing
			#pragma instancing_options renderinglayer

			#include "PainterlyStrokes.hlsl"
			ENDHLSL
		}

		// Strokes in the depth-normals prepass, so decals and depth effects see them
		Pass
		{
			Name "StrokesDepthNormals"
			Tags
			{
				"LightMode" = "DepthNormalsOnly"
			}

			ZWrite On
			Cull Off

			HLSLPROGRAM
			#pragma target 5.0

			#pragma vertex LitPassVertex
			#pragma geometry StrokeGeometry
			#pragma fragment StrokeNormalsFragment

			#pragma shader_feature_local _NORMALMAP
			#pragma shader_feature_local_fragment _ALPHATEST_ON
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

			#pragma multi_compile _ LOD_FADE_CROSSFADE
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
			#pragma multi_compile_instancing
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

			#include "PainterlyStrokes.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

			void StrokeNormalsFragment(
				StrokeVaryings strokeInput
				, out half4 outNormalWS : SV_Target0
			#ifdef _WRITE_RENDERING_LAYERS
				, out uint outRenderingLayers : SV_Target1
			#endif
			)
			{
				Varyings input = strokeInput.lit;
				UNITY_SETUP_INSTANCE_ID(input);
				ClipStroke(strokeInput);
				LODFadeCrossFade(input.positionCS);

				SurfaceData surfaceData;
				InitializeStandardLitSurfaceData(input.uv, surfaceData);
				InputData inputData;
				InitializeInputData(input, surfaceData.normalTS, inputData);
				outNormalWS = half4(PackNormalWSToTexture(inputData.normalWS), 0.0);

			#ifdef _WRITE_RENDERING_LAYERS
				outRenderingLayers = EncodeMeshRenderingLayer();
			#endif
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags
			{
				"LightMode" = "ShadowCaster"
			}

			// -------------------------------------
			// Render State Commands
			ZWrite On
			ZTest LEqual
			ColorMask 0
			Cull[_Cull]

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex PainterlyDepthVertex
			#pragma fragment PainterlyDepthFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _ALPHATEST_ON
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing

			// -------------------------------------
			// Universal Pipeline keywords

			// -------------------------------------
			// Unity defined keywords
			#pragma multi_compile _ LOD_FADE_CROSSFADE

			// This is used during shadow map generation to differentiate between directional and punctual light shadows, as they use different formulas to apply Normal Bias
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

			// -------------------------------------
			// Includes
			#include "PainterlyInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
			#define PAINTERLY_VERTEX ShadowPassVertex
			#define PAINTERLY_SHADOW
			#include "PainterlyDepth.hlsl"

			half4 PainterlyDepthFragment(PainterlyVaryings input) : SV_Target
			{
				ClipPaint(input);
				return ShadowPassFragment(input.lit);
			}
			ENDHLSL
		}

		Pass
		{
			Name "DepthOnly"
			Tags
			{
				"LightMode" = "DepthOnly"
			}

			// -------------------------------------
			// Render State Commands
			ZWrite On
			ColorMask R
			Cull[_Cull]

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex PainterlyDepthVertex
			#pragma fragment PainterlyDepthFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _ALPHATEST_ON
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

			// -------------------------------------
			// Unity defined keywords
			#pragma multi_compile _ LOD_FADE_CROSSFADE

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing

			// -------------------------------------
			// Includes
			#include "PainterlyInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
			#define PAINTERLY_VERTEX DepthOnlyVertex
			#define PAINTERLY_NEEDS_NORMAL
			#include "PainterlyDepth.hlsl"

			half PainterlyDepthFragment(PainterlyVaryings input) : SV_Target
			{
				ClipPaint(input);
				return DepthOnlyFragment(input.lit);
			}
			ENDHLSL
		}

		Pass
		{
			Name "DepthNormals"
			Tags
			{
				"LightMode" = "DepthNormals"
			}

			// -------------------------------------
			// Render State Commands
			ZWrite On
			Cull[_Cull]

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex PainterlyDepthVertex
			#pragma fragment PainterlyDepthFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _NORMALMAP
			#pragma shader_feature_local _ALPHATEST_ON
			#pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
			#pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
			#pragma shader_feature_local_fragment _SCREENSPACEREFLECTIONS_OFF

			// -------------------------------------
			// Unity defined keywords
			#pragma multi_compile _ LOD_FADE_CROSSFADE

			// -------------------------------------
			// Universal Pipeline keywords
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
			#pragma multi_compile _ _WRITE_SMOOTHNESS
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing

			// -------------------------------------
			// Includes
			#include "PainterlyInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
			#define PAINTERLY_VERTEX DepthNormalsVertex
			#define PAINTERLY_DEPTH_NORMALS
			#include "PainterlyDepth.hlsl"

			void PainterlyDepthFragment(
				PainterlyVaryings input
				, out half4 outNormalWS : SV_Target0
			#ifdef _WRITE_RENDERING_LAYERS
				, out uint outRenderingLayers : SV_Target1
			#endif
			)
			{
				ClipPaint(input);
				DepthNormalsFragment(input.lit, outNormalWS
			#ifdef _WRITE_RENDERING_LAYERS
					, outRenderingLayers
			#endif
				);
			}
			ENDHLSL
		}

		Pass
		{
			Name "Meta"
			Tags
			{
				"LightMode" = "Meta"
			}

			// -------------------------------------
			// Render State Commands
			Cull Off

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex UniversalVertexMeta
			#pragma fragment UniversalFragmentMetaLit

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local_fragment _SPECULAR_SETUP
			#pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
			#pragma shader_feature_local_fragment _ALPHATEST_ON
			#pragma shader_feature_local_fragment _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
			#pragma shader_feature_local_fragment _SPECGLOSSMAP
			#pragma shader_feature EDITOR_VISUALIZATION

			// Required for SampleEmission to sample the emission; GI extraction gates emission
			// by the material's GI flags instead of the keyword.
			#define _EMISSION 1

			// -------------------------------------
			// Includes
			#include "PainterlyInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"

			ENDHLSL
		}

		Pass
		{
			Name "MotionVectors"
			Tags { "LightMode" = "MotionVectors" }
			ColorMask RG
			// The worn rim is only cut out in the depth passes. Writing depth here would fill it in again.
			ZWrite Off

			HLSLPROGRAM
			#pragma shader_feature_local _ALPHATEST_ON
			#pragma multi_compile _ LOD_FADE_CROSSFADE
			#pragma shader_feature_local_vertex _ADD_PRECOMPUTED_VELOCITY

			#include "PainterlyInput.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ObjectMotionVectors.hlsl"
			ENDHLSL
		}
	}

	FallBack "Hidden/Universal Render Pipeline/FallbackError"
	CustomEditor "Frauma.Sinek.Editor.PainterlyLitShaderGUI"
}
