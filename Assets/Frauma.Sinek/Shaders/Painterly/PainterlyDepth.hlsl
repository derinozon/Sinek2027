#ifndef FRAUMA_PAINTERLY_DEPTH_INCLUDED
#define FRAUMA_PAINTERLY_DEPTH_INCLUDED

// Wraps one of URP's depth passes so that it loses the same paint as the lit pass.
// Expects PAINTERLY_VERTEX and the include of the URP pass before this file.
#include "PainterlyCoverage.hlsl"

struct PainterlyAttributes {
	Attributes lit;
#ifdef PAINTERLY_NEEDS_NORMAL
	float3 normalOS : NORMAL;
#endif
};

struct PainterlyVaryings {
	Varyings lit;
	float3 paintPositionWS : PAINTPOSITION;
	float3 paintNormalWS : PAINTNORMAL;
	float3 paintViewDir : PAINTVIEWDIR;
};

PainterlyVaryings PainterlyDepthVertex(PainterlyAttributes input) {
	PainterlyVaryings output;
	output.lit = PAINTERLY_VERTEX(input.lit);
	UNITY_SETUP_INSTANCE_ID(input.lit);

#if defined(PAINTERLY_NEEDS_NORMAL)
	float3 positionOS = input.lit.position.xyz;
	float3 normalOS = input.normalOS;
#elif defined(PAINTERLY_DEPTH_NORMALS)
	float3 positionOS = input.lit.positionOS.xyz;
	float3 normalOS = input.lit.normal;
#else
	float3 positionOS = input.lit.positionOS.xyz;
	float3 normalOS = input.lit.normalOS;
#endif
	output.paintPositionWS = TransformObjectToWorld(positionOS);
	output.paintNormalWS = TransformObjectToWorldNormal(normalOS);

#if !defined(PAINTERLY_SHADOW)
	output.paintViewDir = GetWorldSpaceNormalizeViewDir(output.paintPositionWS);
#elif _CASTING_PUNCTUAL_LIGHT_SHADOW
	output.paintViewDir = normalize(_LightPosition - output.paintPositionWS);
#else
	output.paintViewDir = _LightDirection;
#endif
	return output;
}

void ClipPaint(PainterlyVaryings input) {
	UNITY_SETUP_INSTANCE_ID(input.lit);
#ifdef PAINTERLY_SHADOW
	ClipRim(input.paintPositionWS, input.paintNormalWS, normalize(input.paintViewDir), _ShadowErosion);
#else
	ClipRim(input.paintPositionWS, input.paintNormalWS, GetWorldSpaceNormalizeViewDir(input.paintPositionWS), _EdgeErosion);
#endif
}

#endif
