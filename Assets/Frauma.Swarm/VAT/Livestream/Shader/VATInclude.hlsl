#ifndef VAT_INCLUDE
#define VAT_INCLUDE

// Custom Function include for driving a VAT (Vertex Animation Texture) from Shader Graph.
//
// Per-instance animation data comes from a ComputeBuffer set on a MaterialPropertyBlock
// by VATDebugRenderer. It cannot be exposed as a Shader Graph property (graphs have no
// StructuredBuffer port type), so it is declared here and bound by name.
//
// float4 layout: x=startFrame, y=frameCount, z=animTime (0-1), w=unused
StructuredBuffer<float4> _VATInstanceData;

// Samples the baked position texture and blends between the two adjacent frames.
//
// PosTex     - the baked position texture (point filter, no mips, linear/no sRGB)
// UV1        - mesh UV2 from the baker; .x is the vertex's normalised column
// TexHeight  - total frame count baked into the texture
// PositionOS - resulting object-space vertex position
//
// Wire PositionOS into the Vertex stage Position block. It is an absolute position,
// not an offset, so it replaces the incoming position rather than adding to it.
void VATSamplePosition_float(
    UnityTexture2D PosTex,
    float2 UV1,
    float TexHeight,
    out float3 PositionOS)
{
    float4 inst      = _VATInstanceData[unity_InstanceID];
    float startFrame = inst.x;
    float frameCount = inst.y;
    float animTime   = inst.z;

    float frameF = startFrame + animTime * max(frameCount - 1.0, 0.0);
    float texU   = UV1.x;

    float frame0 = floor(frameF);
    float frame1 = min(frame0 + 1.0, startFrame + frameCount - 1.0);
    float frac_t = frameF - frame0;

    float3 pos0 = SAMPLE_TEXTURE2D_LOD(
        PosTex.tex, PosTex.samplerstate,
        float2(texU, (frame0 + 0.5) / TexHeight), 0).xyz;
    float3 pos1 = SAMPLE_TEXTURE2D_LOD(
        PosTex.tex, PosTex.samplerstate,
        float2(texU, (frame1 + 0.5) / TexHeight), 0).xyz;

    PositionOS = lerp(pos0, pos1, frac_t);
}

// Derives a per-pixel world normal from screen-space derivatives of world position.
// The baker writes positions only, so there is no baked normal to sample.
//
// This yields flat/faceted shading — it reconstructs the triangle's plane normal, not a
// smoothed vertex normal. If you need smooth shading, bake a normal texture alongside
// the position texture and sample it the same way instead of using this.
//
// Feed this from a fragment-stage Position (World) node, and set the graph's
// Fragment Normal Space to World so the output lands in the right space.
void VATDeriveNormal_float(float3 PositionWS, out float3 NormalWS)
{
    NormalWS = normalize(cross(ddy(PositionWS), ddx(PositionWS)));
}

#endif
