#ifndef FRAUMA_PAINTERLY_STROKES_INCLUDED
#define FRAUMA_PAINTERLY_STROKES_INCLUDED

#include "PainterlyInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

#define STROKE_LAYERS 3
#define ATLAS_ROWS 8.0

// |N.V| below which a short edge of a rounded surface counts as part of the outline
#define CONTOUR_RANGE 0.3

struct StrokeVaryings {
	Varyings lit;
	float2 strokeUV : STROKEUV; // x: stroke index + position along it, y: 0 inside the model, 1 outermost
	nointerpolation float2 strokeParams : STROKEPARAMS; // x: length / width of one stroke, y: seed
};

struct StrokePath {
	float3 start; // world position at distance 0
	float3 direction;
	float3 outward;
	float3 normal;
	float3 face;
	float edgeStart; // distance at which the mesh edge starts
	float edgeLength; // negative when direction runs against the edge
	float curvature;
	bool contour;
};

uint RedrawStep(uint id, float3 viewDir) {
	if (_StrokeRedrawAngle <= 0.0) {
		return 0;
	}
	float3 cell = floor(viewDir / radians(_StrokeRedrawAngle) + GenerateHashedRandomFloat(id));
	return JenkinsHash(asuint(int3(cell)));
}

// Clip position of a point, with the depth of a point further back along the same view ray
float4 PushedBackHClip(float3 positionWS, float3 viewDir, float pushBack) {
	float4 positionCS = TransformWorldToHClip(positionWS);
	float4 behindCS = TransformWorldToHClip(positionWS - viewDir * pushBack);
	if (positionCS.w > 0.0 && behindCS.w > 0.0) {
		positionCS.z = behindCS.z / behindCS.w * positionCS.w;
	}
	return positionCS;
}

Varyings LerpSurface(Varyings a, Varyings b, float t) {
	Varyings o = a;
	o.uv = lerp(a.uv, b.uv, t);
#if REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR
	o.tangentWS.xyz = lerp(a.tangentWS.xyz, b.tangentWS.xyz, t);
#endif
#if USE_VERTEX_SHADOW_COORD_INTERPOLATOR
	o.shadowCoord = lerp(a.shadowCoord, b.shadowCoord, t);
#endif
#if USE_LIGHTMAP_UV_INTERPOLATOR
	o.staticLightmapUV = lerp(a.staticLightmapUV, b.staticLightmapUV, t);
#endif
#if USE_VERTEX_SH_INTERPOLATOR
	o.vertexSH = lerp(a.vertexSH, b.vertexSH, t);
#endif
#if USE_DYNAMICLIGHTMAP_UV_INTERPOLATOR
	o.dynamicLightmapUV = lerp(a.dynamicLightmapUV, b.dynamicLightmapUV, t);
#endif
#ifdef USE_APV_PROBE_OCCLUSION
	o.probeOcclusion = lerp(a.probeOcclusion, b.probeOcclusion, t);
#endif
	return o;
}

void EmitStrip(Varyings a, Varyings b, StrokePath path, float from, float to, float strokes, float seed, inout TriangleStream<StrokeVaryings> stream) {
	float middle = (from + to) * 0.5;

	for (int i = 0; i < 3; i++) {
		float along = lerp(from, to, i * 0.5);
		float t = saturate((along - path.edgeStart) / path.edgeLength);
		float bend = along - middle;

		float3 positionWS = path.start + path.direction * along - path.outward * (0.5 * path.curvature * bend * bend);
		float3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);

		float3 outward = path.outward;
		if (!path.contour) {
			outward = SafeNormalize(cross(path.direction, viewDir));
			outward *= dot(outward, path.outward) < 0.0 ? -1.0 : 1.0;
		}

		StrokeVaryings o;
		o.lit = LerpSurface(a, b, t);
		o.lit.positionWS = positionWS;
		o.lit.normalWS = path.contour
			? normalize(path.normal + path.direction * (path.curvature * bend))
			: SafeNormalize(lerp(a.normalWS, b.normalWS, t));
		o.strokeParams = float2((to - from) / (strokes * _StrokeWidth), seed);

		float3 inner = positionWS - outward * (_StrokeWidth * (1.0 - _StrokeOverhang));
		o.lit.positionCS = PushedBackHClip(inner, viewDir, _StrokeDepthBias);
		o.strokeUV = float2(i * 0.5 * strokes, 0.0);
		stream.Append(o);

		// Follow the surface where it recedes, so strokes that aren't on the outline stay hidden
		float3 overhang = outward * (_StrokeWidth * _StrokeOverhang);
		float facing = dot(path.face, viewDir);
		float recede = facing > 0.01 ? clamp(dot(overhang, path.face) / facing, 0.0, 2.0 * _StrokeWidth) : 0.0;
		o.lit.positionCS = PushedBackHClip(positionWS + overhang, viewDir, _StrokeDepthBias + recede);
		o.strokeUV.y = 1.0;
		stream.Append(o);
	}
	stream.RestartStrip();
}

// One instance per triangle edge
[instance(3)]
[maxvertexcount(18)]
void StrokeGeometry(triangle Varyings input[3], uint primitiveID : SV_PrimitiveID, uint edgeIndex : SV_GSInstanceID, inout TriangleStream<StrokeVaryings> stream) {
	Varyings a = input[edgeIndex];
	Varyings b = input[(edgeIndex + 1) % 3];
	Varyings c = input[(edgeIndex + 2) % 3];

	float3 edge = b.positionWS - a.positionWS;
	float3 face = cross(edge, c.positionWS - a.positionWS);
	float edgeLength = length(edge);
	float faceLength = length(face);
	if (edgeLength < 1e-5 || faceLength < 1e-10) {
		return;
	}
	face /= faceLength;
	face *= dot(face, a.normalWS + b.normalWS + c.normalWS) < 0.0 ? -1.0 : 1.0;

	float3 middle = (a.positionWS + b.positionWS) * 0.5;
	float3 viewDir = GetWorldSpaceNormalizeViewDir(middle);
	float3 normal = SafeNormalize(a.normalWS + b.normalWS);
	float NdotV = dot(normal, viewDir);
	float flatness = min(dot(a.normalWS, face), min(dot(b.normalWS, face), dot(c.normalWS, face)));

	StrokePath path = (StrokePath)0;
	path.face = face;
	path.normal = normal;
	path.contour = edgeLength < _StrokeLength && flatness < 0.9998 && abs(NdotV) < CONTOUR_RANGE;

	float chance;
	if (path.contour) {
		// Small edges of a rounded surface: ignore the edge's own direction and paint along the outline
		float3 outward = normalize(normal - viewDir * NdotV);
		float3 tangent = cross(outward, viewDir);
		float along = dot(edge, tangent);
		if (abs(along) < abs(dot(edge, outward)) || abs(along) < 1e-5) {
			return;
		}
		path.start = middle;
		path.outward = outward;
		path.direction = tangent + viewDir * clamp(dot(edge, viewDir) / along, -1.0, 1.0);
		path.edgeStart = -0.5 * along;
		path.edgeLength = along;
		path.curvature = clamp(dot(b.normalWS - a.normalWS, tangent) / along, 0.0, 2.0 / _StrokeLength);
		chance = edgeLength / _StrokeLength;
	}
	else {
		if (dot(face, viewDir) <= 0.0) {
			return;
		}
		// Mirroring this face about the edge normal estimates the face on the other side. When that
		// one faces the camera too, the edge isn't on the outline. Hard edges give no estimate.
		float alignment = dot(face, normal);
		float3 neighbour = 2.0 * alignment * normal - face;
		if (alignment < 0.99 && dot(neighbour, viewDir) > 0.1) {
			return;
		}
		path.start = a.positionWS;
		path.direction = edge / edgeLength;
		path.outward = cross(path.direction, viewDir);
		if (dot(path.outward, path.outward) < 1e-4) {
			return;
		}
		path.outward *= dot(path.outward, middle - c.positionWS) < 0.0 ? -1.0 : 1.0;
		path.edgeLength = edgeLength;
		chance = 2.0 * edgeLength / _StrokeWidth;
	}

	uint id = JenkinsHash(uint2(primitiveID, edgeIndex));
	id = JenkinsHash(uint2(id, RedrawStep(id, viewDir)));

	for (uint layer = 0; layer < STROKE_LAYERS; layer++) {
		uint layerID = JenkinsHash(uint2(id, layer));
		if (GenerateHashedRandomFloat(layerID) >= chance) {
			continue;
		}
		float r0 = GenerateHashedRandomFloat(uint2(layerID, 1));
		float r1 = GenerateHashedRandomFloat(uint2(layerID, 2));
		float seed = GenerateHashedRandomFloat(uint2(layerID, 3));

		if (path.contour) {
			float center = (r0 - 0.5) * edgeLength;
			float halfLength = _StrokeLength * lerp(0.35, 0.5, r1);
			EmitStrip(a, b, path, center - halfLength, center + halfLength, 1.0, seed, stream);
		}
		else {
			float overhang = _StrokeWidth * _StrokeOverhang;
			float padding = max(0.0, _StrokeWidth - edgeLength) * 0.5;
			float strokes = max(1.0, round(edgeLength / _StrokeLength * (0.75 + 0.25 * layer)));
			EmitStrip(a, b, path, -padding - overhang * r0, edgeLength + padding + overhang * r1, strokes, seed, stream);
		}
	}
}

// Cuts the brush stroke out of the strip and returns its brightness
float ClipStroke(StrokeVaryings input) {
	float index = floor(input.strokeUV.x);
	uint id = JenkinsHash(uint2(asuint(input.strokeParams.y), uint(max(index, 0.0))));
	float4 random = float4(
		GenerateHashedRandomFloat(uint2(id, 0)),
		GenerateHashedRandomFloat(uint2(id, 1)),
		GenerateHashedRandomFloat(uint2(id, 2)),
		GenerateHashedRandomFloat(uint2(id, 3)));

	float u = input.strokeUV.x - index;
	// Every stroke reaches out a little less than the last and leans a little
	float v = input.strokeUV.y + _StrokeOverhang * 0.5 * (random.x + abs(random.y - 0.5) * 0.5 + (u - 0.5) * (random.y - 0.5));
	clip(1.0 - v);

	// Atlas columns hold strokes of aspect 1, 1, 2 and 4
	float aspect = input.strokeParams.x;
	float2 column = aspect > 3.0 ? float2(0.5, 0.5) : aspect > 1.5 ? float2(0.25, 0.25) : float2(random.y < 0.5 ? 0.0 : 0.125, 0.125);
	float row = floor(random.z * ATLAS_ROWS);

	float2 cell = float2(u, v);
	cell.x = frac(random.w * 16.0) < 0.5 ? 1.0 - cell.x : cell.x;
	cell.y = random.w < 0.5 ? 1.0 - cell.y : cell.y;
	cell = lerp(0.03, 0.97, cell);

	float2 uv = float2(column.x + column.y * cell.x, (row + cell.y) / ATLAS_ROWS);
	float2 scale = float2(column.y, 1.0 / ATLAS_ROWS);
	float alpha = SAMPLE_TEXTURE2D_GRAD(_StrokeAtlas, sampler_StrokeAtlas, uv, ddx(input.strokeUV) * scale, ddy(input.strokeUV) * scale).a;
	clip(alpha - _StrokeCutoff);

	return 1.0 + (random.w * 2.0 - 1.0) * _StrokeTint;
}

// LitPassFragment, with the stroke cut out and tinted
void StrokeLitFragment(
	StrokeVaryings strokeInput
	, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
	, out uint outRenderingLayers : SV_Target1
#endif
) {
	Varyings input = strokeInput.lit;
	UNITY_SETUP_INSTANCE_ID(input);
	UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

	float tint = ClipStroke(strokeInput);
	LODFadeCrossFade(input.positionCS);

	SurfaceData surfaceData;
	InitializeStandardLitSurfaceData(input.uv, surfaceData);
	surfaceData.albedo = saturate(surfaceData.albedo * tint);

	InputData inputData;
	InitializeInputData(input, surfaceData.normalTS, inputData);
	SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
	ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData, IsSpecularSetup());
#endif

	InitializeBakedGIData(input, inputData);

	URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(inputData, surfaceData,
		IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(),
		UseClearCoat() || UseClearCoatMap(), ReceiveShadows(), IsSurfaceTypeTransparent(), UseEnvironmentReflections());
	color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
	outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
	outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
