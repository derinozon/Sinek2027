#ifndef FRAUMA_PAINTERLY_LIT_PASS_INCLUDED
#define FRAUMA_PAINTERLY_LIT_PASS_INCLUDED

#include "PainterlyCoverage.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

void TiltNormal(inout InputData inputData, float3 slopeWS) {
	inputData.normalWS = normalize(inputData.normalWS + slopeWS * _StrokeRelief);
}

// The lighting part of LitPassFragment
half3 ShadePaint(Varyings input, SurfaceData surfaceData, InputData inputData) {
#if defined(_DBUFFER)
	if (!IsSurfaceTypeTransparent()) {
		ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData, IsSpecularSetup());
	}
#endif

	InitializeBakedGIData(input, inputData);

	URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(inputData, surfaceData,
		IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(),
		UseClearCoat() || UseClearCoatMap(), ReceiveShadows(), IsSurfaceTypeTransparent(), UseEnvironmentReflections());
	return ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
}

// LitPassFragment, with the rim worn away and the lighting broken up by brush strokes
void PainterlyLitFragment(
	Varyings input
	, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
	, out uint outRenderingLayers : SV_Target1
#endif
) {
	UNITY_SETUP_INSTANCE_ID(input);
	UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

	ClipRim(input.positionWS, input.normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS), _EdgeErosion);
	LODFadeCrossFade(input.positionCS);

	Paint paint = SamplePaint(input.positionWS, input.normalWS, 1.0);

	SurfaceData surfaceData;
	InitializeStandardLitSurfaceData(input.uv, surfaceData);
	surfaceData.albedo = saturate(surfaceData.albedo * (1.0 + paint.tint * _StrokeTint));

	InputData inputData;
	InitializeInputData(input, surfaceData.normalTS, inputData);
	TiltNormal(inputData, paint.slopeWS);
	SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

	outColor.rgb = ShadePaint(input, surfaceData, inputData);
	outColor.a = OutputAlpha(surfaceData.alpha, IsSurfaceTypeTransparent());
#if defined(_TRANSPARENT_RECEIVE_FOG)
	if (IsSurfaceTypeTransparent()) {
		outColor.rgb = MixVolumetricFog(outColor.rgb, outColor.a, _Blend, UseAlphaPremultiply(), input.positionCS);
	}
#endif

#ifdef _WRITE_RENDERING_LAYERS
	outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
