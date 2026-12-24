#ifndef FRAUMA_PAINTERLY_COVERAGE_INCLUDED
#define FRAUMA_PAINTERLY_COVERAGE_INCLUDED

#include "PainterlyInput.hlsl"

struct Paint {
	float height;
	float tint; // -1 to 1
	float3 slopeWS;
};

float3 ObjectScale() {
	float4x4 m = GetObjectToWorldMatrix();
	return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

// Projects the stroke map along the object's three axes, weighted by how much facingWS points along each.
// The surface normal gives strokes lying on the surface. The view direction gives strokes that lie flat
// on the screen but stay fixed to the object, which is what the outline needs.
Paint SamplePaint(float3 positionWS, float3 facingWS, float tiling) {
	float3 scale = max(ObjectScale(), 1e-5);
	float3 p = TransformWorldToObject(positionWS) * scale * (tiling / _StrokeSize);
	float3 facing = normalize(mul((float3x3)GetWorldToObjectMatrix(), facingWS) * scale);

	float redraw = floor(_Time.y * _StrokeRedrawRate);
	p += frac(redraw * float3(0.7549, 0.5698, 0.3247));

	float3 weights = facing * facing;
	weights *= weights;
	weights *= weights;
	weights /= weights.x + weights.y + weights.z;

	float4 x = SAMPLE_TEXTURE2D(_StrokeMap, sampler_StrokeMap, p.zy);
	float4 y = SAMPLE_TEXTURE2D(_StrokeMap, sampler_StrokeMap, p.xz + 0.37);
	float4 z = SAMPLE_TEXTURE2D(_StrokeMap, sampler_StrokeMap, p.xy + 0.71);

	float4 blended = x * weights.x + y * weights.y + z * weights.z;
	float3 slope = float3(0.0, x.zy * 2.0 - 1.0) * weights.x;
	slope += float3(y.y * 2.0 - 1.0, 0.0, y.z * 2.0 - 1.0) * weights.y;
	slope += float3(z.yz * 2.0 - 1.0, 0.0) * weights.z;

	Paint paint;
	paint.height = blended.r;
	paint.tint = blended.a * 2.0 - 1.0;
	paint.slopeWS = mul((float3x3)GetObjectToWorldMatrix(), slope / scale);
	return paint;
}

// Size of one pixel at this surface, in metres
float PixelSize(float3 positionWS, float3 viewDir) {
	float3 dx = ddx(positionWS);
	float3 dy = ddy(positionWS);
	dx -= viewDir * dot(dx, viewDir);
	dy -= viewDir * dot(dy, viewDir);
	return max(length(dx), length(dy));
}

// Distance to where the surface turns away from the viewer, in metres. Very large on flat surfaces.
float DistanceToContour(float NdotV, float pixelSize) {
	float gradient = length(float2(ddx(NdotV), ddy(NdotV)));
	return 0.5 * NdotV * pixelSize / max(gradient, 1e-6);
}

// Wears the rim of the model away along brush strokes. Half of the paint is gone at the contour itself,
// where the overhanging strokes take over from the same height.
void ClipRim(float3 positionWS, float3 normalWS, float3 viewDir, float erosion) {
	float NdotV = saturate(dot(normalize(normalWS), viewDir));
	float inside = DistanceToContour(NdotV, PixelSize(positionWS, viewDir));
	float height = SamplePaint(positionWS, viewDir, 1.0).height;
	if (erosion > 0.0) {
		float threshold = 0.5 * saturate(1.0 - inside / erosion) * saturate(3.0 - 4.0 * NdotV);
		clip(height - threshold);
	}
}

#endif
