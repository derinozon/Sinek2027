#ifndef FRAUMA_PAINTERLY_STROKES_INCLUDED
#define FRAUMA_PAINTERLY_STROKES_INCLUDED

#include "PainterlyLitPass.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

#define KIND_PAINT 0.0
#define KIND_SKETCH_FLAT 1.0
#define KIND_SKETCH_CURVED 2.0

// Flecks reach this many times further out than the overhanging strokes
#define FLECK_REACH 2.0

struct StrokeVaryings {
	Varyings lit;
	float3 edge : STROKEEDGE; // x: metres along the edge, y: metres out from it, z: edge length
	nointerpolation float2 kind : STROKEKIND; // x: KIND_*, y: paint height needed at the edge, or sketch line index
};

float PixelsPerMetre(float3 positionWS) {
	float w = max(TransformWorldToHClip(positionWS).w, 1e-4);
	return abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / (IsPerspectiveProjection() ? w : 1.0);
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

// Band that faces the camera, from "inner" to "outer" metres outside the edge ab
void EmitBand(Varyings a, Varyings b, float3 outward, float3 normalA, float3 normalB, float inner, float outer, float padding, float2 kind, inout TriangleStream<StrokeVaryings> stream) {
	float3 edge = b.positionWS - a.positionWS;
	float edgeLength = length(edge);
	float3 direction = edge / edgeLength;

	for (int i = 0; i < 4; i++) {
		float along = i < 2 ? -padding : edgeLength + padding;
		float out_ = (i & 1) == 0 ? inner : outer;
		float t = saturate(along / edgeLength);

		StrokeVaryings o;
		o.lit = LerpSurface(a, b, t);
		o.lit.positionWS = a.positionWS + direction * along + outward * out_;
		o.lit.normalWS = lerp(normalA, normalB, t);
		o.lit.positionCS = TransformWorldToHClip(o.lit.positionWS);
		o.edge = float3(along, out_, edgeLength);
		o.kind = kind;
		stream.Append(o);
	}
	stream.RestartStrip();
}

// The outline's normal, leaning towards the camera so the stroke is lit like the surface next to it
float3 ContourNormal(float3 normalWS, float3 viewDir, float lean) {
	return SafeNormalize(SafeNormalize(normalWS - viewDir * dot(normalWS, viewDir)) + viewDir * lean);
}

// One instance per triangle edge. Triangles facing away from the camera grow outwards past the outline;
// whatever doesn't clear the outline stays hidden behind the model.
[instance(3)]
[maxvertexcount(8)]
void StrokeGeometry(triangle Varyings input[3], uint edgeIndex : SV_GSInstanceID, inout TriangleStream<StrokeVaryings> stream) {
	Varyings a = input[edgeIndex];
	Varyings b = input[(edgeIndex + 1) % 3];
	Varyings c = input[(edgeIndex + 2) % 3];

	float3 edge = b.positionWS - a.positionWS;
	float3 face = cross(edge, c.positionWS - a.positionWS);
	float faceLength = length(face);
	if (faceLength < 1e-12 || dot(edge, edge) < 1e-12) {
		return;
	}
	face /= faceLength;
	face *= dot(face, a.normalWS + b.normalWS + c.normalWS) < 0.0 ? -1.0 : 1.0;

	float3 viewDir = GetWorldSpaceNormalizeViewDir((a.positionWS + b.positionWS + c.positionWS) / 3.0);
	float3 facing = float3(dot(a.normalWS, viewDir), dot(b.normalWS, viewDir), dot(c.normalWS, viewDir));
	bool curved = min(dot(a.normalWS, face), min(dot(b.normalWS, face), dot(c.normalWS, face))) < 0.9998;
	float pixels = PixelsPerMetre(a.positionWS);

	// Sketch lines around curved surfaces: the outline of a slightly inflated, slightly shifted copy
	if (curved && edgeIndex != 2 && _SketchAmount > 0.0 && _SketchOffset * pixels > 1.0
		&& min(facing.x, min(facing.y, facing.z)) < 0.5 && max(facing.x, max(facing.y, facing.z)) > -0.5) {
		float3 shift = edgeIndex == 0 ? float3(0.35, 0.2, -0.3) : float3(-0.3, 0.35, 0.25);
		float inflate = edgeIndex == 0 ? 0.8 : 1.15;
		for (int i = 0; i < 3; i++) {
			StrokeVaryings o;
			o.lit = input[i];
			o.lit.positionWS += (input[i].normalWS * inflate + shift) * _SketchOffset;
			o.lit.positionCS = TransformWorldToHClip(o.lit.positionWS);
			o.edge = 0.0;
			o.kind = float2(KIND_SKETCH_CURVED, edgeIndex);
			stream.Append(o);
		}
		stream.RestartStrip();
	}

	if (dot(face, viewDir) >= 0.0 || (curved && max(facing.x, max(facing.y, facing.z)) < -0.7)) {
		return;
	}

	float3 edgeViewDir = GetWorldSpaceNormalizeViewDir((a.positionWS + b.positionWS) * 0.5);
	float3 outward = cross(edge, edgeViewDir);
	if (dot(outward, outward) < 1e-12) {
		return;
	}
	outward = normalize(outward);
	outward *= dot(outward, (a.positionWS + b.positionWS) * 0.5 - c.positionWS) < 0.0 ? -1.0 : 1.0;

	float lean = curved ? 0.2 : 0.7;
	float3 normalA = curved ? ContourNormal(a.normalWS, edgeViewDir, lean) : normalize(outward + edgeViewDir * lean);
	float3 normalB = curved ? ContourNormal(b.normalWS, edgeViewDir, lean) : normalA;

	float reach = _EdgeOverhang * (_EdgeFlecks > 0.0 ? FLECK_REACH : 1.0);
	if (reach * pixels > 0.75) {
		// On curved surfaces the rim has already lost half its paint here. Hard edges start fully covered.
		EmitBand(a, b, outward, normalA, normalB, 0.0, reach, reach, float2(KIND_PAINT, curved ? 0.5 : 0.0), stream);
	}

	// Skips the diagonal of a quad: the longest edge, opposite a right angle
	bool diagonal = dot(a.positionWS - c.positionWS, b.positionWS - c.positionWS) < 1e-3 * dot(edge, edge);
	if (!curved && !diagonal && _SketchAmount > 0.0 && _SketchOffset * pixels > 1.0) {
		EmitBand(a, b, outward, normalA, normalB, _SketchOffset * 0.5, _SketchOffset * 1.5, _SketchOffset, float2(KIND_SKETCH_FLAT, 0.0), stream);
	}
}

bool IsSketch(StrokeVaryings input) {
	return input.kind.x != KIND_PAINT;
}

Paint ClipStroke(StrokeVaryings input) {
	float3 positionWS = input.lit.positionWS;
	float3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);
	float pixelSize = PixelSize(positionWS, viewDir);
	float contour = DistanceToContour(abs(dot(normalize(input.lit.normalWS), viewDir)), pixelSize);

	Paint paint = SamplePaint(positionWS, viewDir, 1.0);
	float broad = SamplePaint(positionWS, viewDir, 0.31).height;
	float loose = SamplePaint(positionWS + 0.37 * _StrokeSize, viewDir, 1.7).height;

	float visible;
	if (IsSketch(input)) {
		float wobble = (broad - 0.5) * 0.6 * _SketchOffset;
		float dist = input.kind.x == KIND_SKETCH_FLAT ? abs(input.edge.y - _SketchOffset - wobble) : contour;
		// The line swells, thins and breaks off like a dry brush
		float pressure = saturate((broad - (1.0 - _SketchAmount)) * 3.0) * lerp(0.4, 1.0, paint.height);
		visible = pressure > 0.05 ? max(_SketchWidth, pixelSize) * pressure - dist : -1.0;
	}
	else {
		// Every triangle that covers a pixel tests its own distance, so the nearest edge decides
		float past = max(max(-input.edge.x, input.edge.x - input.edge.z), 0.0);
		float dist = length(float2(past, input.edge.y));
		float overhang = max(_EdgeOverhang, 1e-5);
		float strokes = paint.height - lerp(input.kind.y, 1.0, saturate(dist / overhang));
		float flecks = loose - (1.0 - 0.3 * _EdgeFlecks * saturate(1.0 - dist / (overhang * FLECK_REACH)));
		visible = max(strokes, flecks) - 1e-4;
	}
	clip(visible);
	return paint;
}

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

	Paint paint = ClipStroke(strokeInput);
	LODFadeCrossFade(input.positionCS);

	SurfaceData surfaceData;
	InitializeStandardLitSurfaceData(input.uv, surfaceData);
	surfaceData.albedo *= IsSketch(strokeInput) ? _SketchColor.rgb : _EdgeTint.rgb * (1.0 + paint.tint * _StrokeTint);
	surfaceData.albedo = saturate(surfaceData.albedo);
	surfaceData.alpha = 1.0;

	// Lit from slightly in front, or the model's own shadow would darken strokes along lit edges
	input.positionWS += (GetWorldSpaceNormalizeViewDir(input.positionWS) + normalize(input.normalWS)) * _EdgeOverhang;

	InputData inputData;
	InitializeInputData(input, surfaceData.normalTS, inputData);
	TiltNormal(inputData, paint.slopeWS);
	SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

	outColor = half4(ShadePaint(input, surfaceData, inputData), 1.0);

#ifdef _WRITE_RENDERING_LAYERS
	outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
