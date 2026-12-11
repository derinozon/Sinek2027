#ifndef FRAUMA_VAT_INCLUDE
#define FRAUMA_VAT_INCLUDE

// Custom Function include for driving a Frauma VAT (Vertex Animation Texture) from
// Shader Graph. Pair with a mesh baked by FraumaVATBaker: its UV2 channel (Shader
// Graph's "UV1") holds each vertex's normalised column in the texture.
//
// Unlike the project's older VATInclude.hlsl, frame timing (StartFrame/FrameCount/
// NormalizedTime) is passed in as plain floats rather than read from a hardcoded
// StructuredBuffer inside the function. That keeps this file usable both for a
// single animated object (wire the floats to exposed Material properties) and for
// GPU-instanced swarms (wire them from a per-instance buffer upstream in the graph,
// the same way the existing crowd renderer already does) — the sampling math
// doesn't need to know or care which.

// Samples the baked position texture and blends between the two adjacent frames.
//
// PosTex        - baked position texture (RGBAFloat/RGBAHalf, Point filter, Clamp,
//                  no mips, linear/no sRGB — FraumaVATBaker sets all of this on the
//                  asset directly, not via a TextureImporter, so it can't drift on
//                  reimport)
// UV2           - mesh UV2 from the baker ("UV1" in Shader Graph); .x is the
//                  vertex's normalised column
// TexHeight     - total frame rows baked into the texture (FraumaVATClipData.totalFrames)
// StartFrame    - first row of the active clip (FraumaVATClipData.ClipStrip.startFrame)
// FrameCount    - row count of the active clip (FraumaVATClipData.ClipStrip.frameCount)
// NormalizedTime- 0..1 playback position within the clip
// PositionOS    - resulting object-space vertex position
//
// Wire PositionOS into the Vertex stage Position block. It is an absolute position,
// not an offset, so it replaces the incoming position rather than adding to it.
void VATSamplePosition_float(
    UnityTexture2D PosTex,
    float2 UV2,
    float TexHeight,
    float StartFrame,
    float FrameCount,
    float NormalizedTime,
    out float3 PositionOS)
{
    float frameF = StartFrame + saturate(NormalizedTime) * max(FrameCount - 1.0, 0.0);
    float frame0 = floor(frameF);
    float frame1 = min(frame0 + 1.0, StartFrame + FrameCount - 1.0);
    float frac_t = frameF - frame0;

    float3 pos0 = SAMPLE_TEXTURE2D_LOD(
        PosTex.tex, PosTex.samplerstate,
        float2(UV2.x, (frame0 + 0.5) / TexHeight), 0).xyz;
    float3 pos1 = SAMPLE_TEXTURE2D_LOD(
        PosTex.tex, PosTex.samplerstate,
        float2(UV2.x, (frame1 + 0.5) / TexHeight), 0).xyz;

    PositionOS = lerp(pos0, pos1, frac_t);
}

// Same sampling as above but for a baked normal texture (same dimensions/UV as the
// position texture). Prefer this over VATDeriveNormal_float below when the baker
// was run with "Bake Normals" on — it gives smooth per-vertex shading instead of
// faceted per-triangle shading.
//
// Wire NormalOS into the Vertex stage Normal block (it's object-space, matching the
// block's default input space).
void VATSampleNormal_float(
    UnityTexture2D NormalTex,
    float2 UV2,
    float TexHeight,
    float StartFrame,
    float FrameCount,
    float NormalizedTime,
    out float3 NormalOS)
{
    float frameF = StartFrame + saturate(NormalizedTime) * max(FrameCount - 1.0, 0.0);
    float frame0 = floor(frameF);
    float frame1 = min(frame0 + 1.0, StartFrame + FrameCount - 1.0);
    float frac_t = frameF - frame0;

    float3 n0 = SAMPLE_TEXTURE2D_LOD(
        NormalTex.tex, NormalTex.samplerstate,
        float2(UV2.x, (frame0 + 0.5) / TexHeight), 0).xyz;
    float3 n1 = SAMPLE_TEXTURE2D_LOD(
        NormalTex.tex, NormalTex.samplerstate,
        float2(UV2.x, (frame1 + 0.5) / TexHeight), 0).xyz;

    NormalOS = normalize(lerp(n0, n1, frac_t));
}

// Fallback for when no normal texture was baked. Derives a per-pixel world normal
// from screen-space derivatives of world position — this yields flat/faceted
// shading (the triangle's plane normal, not a smoothed vertex normal).
//
// Feed this from a fragment-stage Position (World) node, and set the graph's
// Fragment Normal Space to World so the output lands in the right space.
void VATDeriveNormal_float(float3 PositionWS, out float3 NormalWS)
{
    NormalWS = normalize(cross(ddy(PositionWS), ddx(PositionWS)));
}

#endif
