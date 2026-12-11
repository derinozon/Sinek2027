Shader "Frauma/Brush Stroke"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _HueShift ("Random Hue Shift", Range(0, 1)) = 0
    }

    HLSLINCLUDE
    #pragma target 4.5

    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

    #define ALPHA_CUTOFF 0.5

    TEXTURE2D(_MainTex);
    SAMPLER(sampler_MainTex);

    // SRP Batcher compatible
    CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        float  _HueShift;
    CBUFFER_END

    struct Attributes
    {
        float3 positionOS : POSITION;
        float2 uv         : TEXCOORD0;
        float4 color      : COLOR;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv         : TEXCOORD0;
        float4 color      : TEXCOORD1;
        nointerpolation float hueOffset : TEXCOORD2;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        ZERO_INITIALIZE(Varyings, output);
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

        output.positionCS = TransformObjectToHClip(input.positionOS);
        output.uv         = TRANSFORM_TEX(input.uv, _MainTex);
        output.color      = input.color;

        // Per-stroke random seeded by the quantized vertex color, in [-_HueShift, _HueShift]
        uint3 seed       = uint3(input.color.rgb * 255.0 + 0.5);
        output.hueOffset = (GenerateHashedRandomFloat(seed) * 2.0 - 1.0) * _HueShift;
        return output;
    }

    // Texture * vertex color, clipped at the hardcoded cutoff
    float4 SampleStroke(Varyings input)
    {
        float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
        clip(c.a - ALPHA_CUTOFF);
        return c;
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType"     = "TransparentCutout"
            "Queue"          = "AlphaTest"
        }

        // Depth prepass (HDRP renders this for forward-only materials)
        Pass
        {
            Name "DepthForwardOnly"
            Tags { "LightMode" = "DepthForwardOnly" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment FragDepth

            void FragDepth(Varyings input)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SampleStroke(input);
            }
            ENDHLSL
        }

        // Color
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 c = SampleStroke(input);
                float3 hsv = RgbToHsv(c.rgb);
                hsv.x += input.hueOffset;
                return float4(HsvToRgb(hsv), 1.0);
            }
            ENDHLSL
        }

        // Shadows (respects the cutout)
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment FragShadow

            void FragShadow(Varyings input)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SampleStroke(input);
            }
            ENDHLSL
        }
    }
}
