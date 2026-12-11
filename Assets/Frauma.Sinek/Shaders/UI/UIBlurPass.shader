Shader "Hidden/Frauma/UIBlurPass" {
	HLSLINCLUDE
	#pragma target 4.5

	#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
	#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

	TEXTURE2D_X(_UIBlurCoarse);
	float _UIBlurFraction;

	float2 SourceTexelSize() {
		uint width, height, elements;
	#if defined(USE_TEXTURE2D_X_AS_ARRAY)
		_BlitTexture.GetDimensions(width, height, elements);
	#else
		_BlitTexture.GetDimensions(width, height);
	#endif
		return 1.0 / float2(width, height);
	}

	float3 Tap(float2 uv) {
		return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0.0).rgb;
	}

	float4 Downsample(Varyings input) : SV_Target {
		UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
		float2 uv = input.texcoord;
		float2 texel = SourceTexelSize();

		float3 a = Tap(uv + texel * float2(-2.0, -2.0));
		float3 b = Tap(uv + texel * float2( 0.0, -2.0));
		float3 c = Tap(uv + texel * float2( 2.0, -2.0));
		float3 d = Tap(uv + texel * float2(-1.0, -1.0));
		float3 e = Tap(uv + texel * float2( 1.0, -1.0));
		float3 f = Tap(uv + texel * float2(-2.0,  0.0));
		float3 g = Tap(uv);
		float3 h = Tap(uv + texel * float2( 2.0,  0.0));
		float3 i = Tap(uv + texel * float2(-1.0,  1.0));
		float3 j = Tap(uv + texel * float2( 1.0,  1.0));
		float3 k = Tap(uv + texel * float2(-2.0,  2.0));
		float3 l = Tap(uv + texel * float2( 0.0,  2.0));
		float3 m = Tap(uv + texel * float2( 2.0,  2.0));

		float3 color = (d + e + i + j) * 0.125;
		color += (a + b + g + f) * 0.03125;
		color += (b + c + h + g) * 0.03125;
		color += (f + g + l + k) * 0.03125;
		color += (g + h + m + l) * 0.03125;
		return float4(color, 1.0);
	}

	float4 Composite(Varyings input) : SV_Target {
		UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
		float3 fine = Tap(input.texcoord);
		float3 coarse = SAMPLE_TEXTURE2D_X_LOD(_UIBlurCoarse, sampler_LinearClamp, input.texcoord, 0.0).rgb;
		return float4(lerp(fine, coarse, _UIBlurFraction), 1.0);
	}
	ENDHLSL

	SubShader {
		Tags { "RenderPipeline" = "UniversalPipeline" }
		ZWrite Off
		ZTest Always
		Blend Off
		Cull Off

		Pass {
			Name "UI Blur Downsample"

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Downsample
			ENDHLSL
		}

		Pass {
			Name "UI Blur Composite"

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Composite
			ENDHLSL
		}
	}
	Fallback Off
}
