#ifndef FRAUMA_PAINTERLY_INPUT_INCLUDED
#define FRAUMA_PAINTERLY_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"

// LitInput.hlsl ends its UnityPerMaterial buffer with this macro. Extending it is what keeps the
// stroke properties in that buffer, which the SRP Batcher requires.
#undef UNITY_TEXTURE_STREAMING_DEBUG_VARS
#define UNITY_TEXTURE_STREAMING_DEBUG_VARS \
	float4 unity_MipmapStreaming_DebugTex_ST; \
	float4 unity_MipmapStreaming_DebugTex_TexelSize; \
	float4 unity_MipmapStreaming_DebugTex_MipInfo; \
	float4 unity_MipmapStreaming_DebugTex_StreamInfo; \
	float _StrokeLength; \
	float _StrokeWidth; \
	float _StrokeOverhang; \
	float _StrokeCutoff; \
	float _StrokeTint; \
	float _StrokeDepthBias; \
	float _StrokeRedrawAngle

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

TEXTURE2D(_StrokeAtlas);
SAMPLER(sampler_StrokeAtlas);

#endif
