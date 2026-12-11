#include "ShaderApiReflectionSupport.hlsl"

#ifndef FRAUMA_DISPLACE_INCLUDE
#define FRAUMA_DISPLACE_INCLUDE

float3 _Center;   // global, driven by DisplacementObject via Shader.SetGlobalVector
float  _Radius;   // global, driven by DisplacementObject via Shader.SetGlobalFloat
float  _Falloff;  // global, driven by DisplacementObject via Shader.SetGlobalFloat
float  _Strength; // global, driven by DisplacementObject via Shader.SetGlobalFloat

// Displaces a single world-space point. Called three times for normal recompute.
float3 SphereDisplacePos(float3 posWS, float3 centerWS) {
    float3 delta = posWS - centerWS;
    float  dist  = length(delta);
    float3 dir   = dist > 1e-5 ? delta / dist : float3(0, 1, 0);

    float target   = max(dist, _Radius);                                          // wrap: never inside the sphere
    float shoulder = _Radius + _Falloff * (1.0 - smoothstep(_Radius, _Radius + _Falloff, dist)); // rounded bulge
    target = max(target, shoulder);

    float newDist = lerp(dist, target, saturate(_Strength));
    return centerWS + dir * newDist;
}

/// <funchints>
///     <sg:ProviderKey>Frauma.Sinek.SphereDisplace</sg:ProviderKey>
///     <sg:DisplayName>Sphere Displace</sg:DisplayName>
///     <sg:SearchCategory>Frauma/Deformation</sg:SearchCategory>
///     <sg:SearchName>Sphere Displace</sg:SearchName>
///     <sg:SearchTerms>Sphere, Displace, Deform, Vertex</sg:SearchTerms>
/// </funchints>
/// <paramhints name="Epsilon">
///     <sg:Default>0.01</sg:Default>
/// </paramhints>
UNITY_EXPORT_REFLECTION
void SphereDisplace(
    float3 PositionWS,   // vertex, from a Position node set to World space
    float3 NormalWS,     // from a Normal node set to World space
    float3 TangentWS,    // from a Tangent node set to World space
    float  Epsilon,      // neighbour sampling distance, world units (~0.01)
    out float3 OutPositionOS,
    out float3 OutNormalOS)
{
    float3 centerWS = GetCameraRelativePositionWS(_Center); // HDRP camera-relative fix

    // Surface basis in world space to offset the neighbour samples along.
    float3 t = normalize(TangentWS);
    float3 b = normalize(cross(NormalWS, t));

    // Displace the vertex and two tangent-plane neighbours.
    float3 p  = SphereDisplacePos(PositionWS,               centerWS);
    float3 pt = SphereDisplacePos(PositionWS + t * Epsilon, centerWS);
    float3 pb = SphereDisplacePos(PositionWS + b * Epsilon, centerWS);

    // Rebuild the normal from the displaced tangent plane.
    float3 nWS = normalize(cross(pt - p, pb - p));
    if (dot(nWS, NormalWS) < 0.0) nWS = -nWS; // keep it facing outward

    OutPositionOS = TransformWorldToObject(p);
    OutNormalOS   = TransformWorldToObjectNormal(nWS);
}
#endif
