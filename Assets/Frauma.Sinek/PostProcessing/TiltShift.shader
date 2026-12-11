Shader "Hidden/Shader/TiltShift"
{
    HLSLINCLUDE

    #pragma target 4.5
    #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch

    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    // --- Effect parameters (set from TiltShiftFeature.cs) ---
    float _Intensity;
    float _Center;
    float _AreaSize;
    float _Falloff;
    float _BlurSize;
    float _Saturation;
    int   _SampleCount;

    // Explicit LOD avoids gradient instructions inside the dynamic-count blur loop
    // (gradients would force an unroll the compiler can't resolve). The camera color
    // has no mip chain, so LOD 0 is the only valid level anyway.
    float3 SampleColor(float2 uv)
    {
        return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0.0).rgb;
    }

    // Golden-angle spiral disk blur. Samples are spread uniformly across a disk so the
    // tap count scales cleanly with quality without changing the visual radius.
    float3 BlurColor(float2 uv, float radius)
    {
        // Aspect correction keeps the disk circular regardless of resolution.
        float aspect = _ScreenParams.y / _ScreenParams.x; // height / width
        float2 r = float2(radius * aspect, radius);

        const float goldenAngle = 2.39996323; // radians

        float3 acc = 0.0;
        int count = max(_SampleCount, 1);

        for (int i = 0; i < count; i++)
        {
            float t      = (float(i) + 0.5) / count;
            float dist   = sqrt(t);                 // uniform disk distribution
            float angle  = float(i) * goldenAngle;
            float2 offset = float2(cos(angle), sin(angle)) * dist;
            acc += SampleColor(uv + offset * r);
        }
        return acc / count;
    }

    float Luminance3(float3 c)
    {
        return dot(c, float3(0.2126, 0.7152, 0.0722));
    }

    float4 CustomPostProcess(Varyings input) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

        float2 uv = input.texcoord;
        float3 sharp = SampleColor(uv);

        // Distance from the focus band, then ramp to full blur over _Falloff.
        float dist   = abs(uv.y - _Center);
        float weight = smoothstep(_AreaSize, _AreaSize + _Falloff, dist) * _Intensity;

        if (weight <= 0.0001)
            return float4(sharp, 1.0);

        float3 blurred = BlurColor(uv, _BlurSize * weight);

        // Optional saturation push in defocused regions (miniature feel).
        if (_Saturation > 0.0)
        {
            float l = Luminance3(blurred);
            blurred = lerp(blurred, lerp(l.xxx, blurred, 1.0 + _Saturation), weight);
        }

        float3 result = lerp(sharp, blurred, weight);
        return float4(result, 1.0);
    }

    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Tilt Shift"

            ZWrite Off
            ZTest Always
            Blend Off
            Cull Off

            HLSLPROGRAM
                #pragma fragment CustomPostProcess
                #pragma vertex Vert
            ENDHLSL
        }
    }
    Fallback Off
}
