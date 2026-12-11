#include "ShaderApiReflectionSupport.hlsl"

#ifndef FRAUMA_BRUSH_STROKE_INCLUDE
#define FRAUMA_BRUSH_STROKE_INCLUDE

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

/// <funchints>
///     <sg:ProviderKey>Frauma.Sinek.BrushStrokeColor</sg:ProviderKey>
///     <sg:DisplayName>Brush Stroke Color</sg:DisplayName>
///     <sg:SearchCategory>Frauma/Color</sg:SearchCategory>
///     <sg:SearchName>Brush Stroke Color</sg:SearchName>
///     <sg:SearchTerms>Brush, Stroke, Hue, Random, Brightness, Color</sg:SearchTerms>
/// </funchints>
/// <paramhints name="TexColor">
///     <sg:Color />
///     <sg:Default>1,1,1,1</sg:Default>
/// </paramhints>
/// <paramhints name="VertColor">
///     <VertexColor/>
/// </paramhints>
/// <paramhints name="HueShift">
///     <sg:Range>0, 1</sg:Range>
///     <sg:Default>0</sg:Default>
/// </paramhints>
/// <paramhints name="Brightness">
///     <sg:Range>0, 1</sg:Range>
///     <sg:Default>1</sg:Default>
/// </paramhints>
UNITY_EXPORT_REFLECTION
void BrushStrokeColor(
    float4 TexColor,
    float4 VertColor,
    float  HueShift,
    float  Brightness,
    out float3 BaseColor,
    out float  Alpha)
{
    float4 c = TexColor * VertColor;

    // Per-stroke random seeded by the quantized vertex color, in [-HueShift, HueShift]
    uint3 seed      = uint3(VertColor.rgb * 255.0 + 0.5);
    float hueOffset = (GenerateHashedRandomFloat(seed) * 2.0 - 1.0) * HueShift;

    float3 hsv = RgbToHsv(c.rgb);
    hsv.x += hueOffset;

    BaseColor = HsvToRgb(hsv) * Brightness;
    Alpha     = c.a;
}

#endif
