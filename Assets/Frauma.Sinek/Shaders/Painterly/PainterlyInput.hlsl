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
	float4 _EdgeTint; \
	float4 _SketchColor; \
	float _StrokeSize; \
	float _StrokeRelief; \
	float _StrokeTint; \
	float _StrokeRedrawRate; \
	float _EdgeErosion; \
	float _EdgeOverhang; \
	float _EdgeFlecks; \
	float _ShadowErosion; \
	float _SketchAmount; \
	float _SketchOffset; \
	float _SketchWidth

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

// r: paint height, evenly distributed so that "height > t" always keeps 1 - t of the area
// gb: slope of the paint, a: random value per stroke
TEXTURE2D(_StrokeMap);
SAMPLER(sampler_StrokeMap);

#endif
