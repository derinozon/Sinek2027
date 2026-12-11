// Hand-written HDRP shader for FraumaVATBaker output. No Shader Graph asset involved.
//
// This is deliberately Unlit: one forward pass, no light-loop sampling, no shadow
// receiving, no DepthOnly/ShadowCaster/MotionVectors passes. That keeps it short
// enough to hand-verify. A full PBR HDRP/Lit-equivalent shader has to hand-implement
// GetSurfaceAndBuiltinData and the GBuffer/DepthOnly/ShadowCaster pass family used by
// HDRP's real Lit shader — thousands of lines, and not something I can compile-check
// here, so it isn't attempted. If you outgrow Unlit, the Shader Graph route from
// FraumaVATInclude.hlsl is the safer way to get real PBR lighting: Shader Graph
// generates all of those extra passes correctly for whatever HDRP package version
// you have installed.
//
// HDRP's package include paths have moved between versions before. If this fails to
// compile with a "file not found" on the #include lines, open any stock HDRP shader
// in your installed package version (e.g. search Packages/com.unity.render-pipelines.
// high-definition for ShaderVariables.hlsl) and match the paths from there.
Shader "Frauma/Swarm/FraumaVAT_Unlit"
{
    Properties
    {
        _BaseColorMap("Base Color", 2D) = "white" {}
        _BaseColor("Base Color Tint", Color) = (1, 1, 1, 1)

        [Space(10)]
        _VATPosTex("VAT Position Texture", 2D) = "black" {}
        _VATNormalTex("VAT Normal Texture", 2D) = "black" {}
        [Toggle(_USE_VAT_NORMALS)] _UseVATNormals("Use Baked Normals", Float) = 0

        [Space(10)]
        _VATTexHeight("VAT Tex Height (totalFrames)", Float) = 1
        _VATStartFrame("VAT Start Frame", Float) = 0
        _VATFrameCount("VAT Frame Count", Float) = 1
        _VATNormalizedTime("VAT Normalized Time", Range(0, 1)) = 0

        [Space(10)]
        [Toggle(_FAKE_SHADING)] _FakeShading("Fake Directional Shading", Float) = 1
        _VATFakeLightDir("Fake Light Direction (object space)", Vector) = (0.4, 0.8, 0.4, 0)
        _VATFakeShadingMin("Fake Shading Min", Range(0, 1)) = 0.35

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "ForwardOnly" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_VAT_NORMALS
            #pragma shader_feature_local _FAKE_SHADING

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D(_BaseColorMap); SAMPLER(sampler_BaseColorMap);
            TEXTURE2D(_VATPosTex);    SAMPLER(sampler_VATPosTex);
            TEXTURE2D(_VATNormalTex); SAMPLER(sampler_VATNormalTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColorMap_ST;
                float4 _BaseColor;
                float _VATTexHeight;
                float _VATStartFrame;
                float _VATFrameCount;
                float _VATNormalizedTime;
                float4 _VATFakeLightDir;
                float _VATFakeShadingMin;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1; // mesh.uv2 — baked VAT column from FraumaVATBaker
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Same math as VATSamplePosition_float in FraumaVATInclude.hlsl.
            float3 SampleVATPosition(float2 uv2)
            {
                float frameF = _VATStartFrame + saturate(_VATNormalizedTime) * max(_VATFrameCount - 1.0, 0.0);
                float frame0 = floor(frameF);
                float frame1 = min(frame0 + 1.0, _VATStartFrame + _VATFrameCount - 1.0);
                float t = frameF - frame0;

                float3 p0 = SAMPLE_TEXTURE2D_LOD(_VATPosTex, sampler_VATPosTex, float2(uv2.x, (frame0 + 0.5) / _VATTexHeight), 0).xyz;
                float3 p1 = SAMPLE_TEXTURE2D_LOD(_VATPosTex, sampler_VATPosTex, float2(uv2.x, (frame1 + 0.5) / _VATTexHeight), 0).xyz;
                return lerp(p0, p1, t);
            }

            #if defined(_USE_VAT_NORMALS)
            float3 SampleVATNormal(float2 uv2)
            {
                float frameF = _VATStartFrame + saturate(_VATNormalizedTime) * max(_VATFrameCount - 1.0, 0.0);
                float frame0 = floor(frameF);
                float frame1 = min(frame0 + 1.0, _VATStartFrame + _VATFrameCount - 1.0);
                float t = frameF - frame0;

                float3 n0 = SAMPLE_TEXTURE2D_LOD(_VATNormalTex, sampler_VATNormalTex, float2(uv2.x, (frame0 + 0.5) / _VATTexHeight), 0).xyz;
                float3 n1 = SAMPLE_TEXTURE2D_LOD(_VATNormalTex, sampler_VATNormalTex, float2(uv2.x, (frame1 + 0.5) / _VATTexHeight), 0).xyz;
                return normalize(lerp(n0, n1, t));
            }
            #endif

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 positionOS = SampleVATPosition(IN.uv1);

                OUT.positionWS = TransformObjectToWorld(positionOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);

                #if defined(_USE_VAT_NORMALS)
                    OUT.normalWS = TransformObjectToWorldNormal(SampleVATNormal(IN.uv1));
                #else
                    // Bind-pose normalOS is meaningless once the vertex has been moved
                    // by the VAT — deriving from screen-space position derivatives in
                    // the fragment stage instead (see Frag below) gives a correct, if
                    // faceted, normal without needing a baked normal texture.
                    OUT.normalWS = 0;
                #endif

                OUT.uv0 = TRANSFORM_TEX(IN.uv0, _BaseColorMap);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float4 color = SAMPLE_TEXTURE2D(_BaseColorMap, sampler_BaseColorMap, IN.uv0) * _BaseColor;

                #if defined(_FAKE_SHADING)
                    #if defined(_USE_VAT_NORMALS)
                        float3 N = normalize(IN.normalWS);
                    #else
                        float3 N = normalize(cross(ddy(IN.positionWS), ddx(IN.positionWS)));
                    #endif
                    float3 L = normalize(_VATFakeLightDir.xyz);
                    float ndotl = saturate(dot(N, L));
                    color.rgb *= lerp(_VATFakeShadingMin, 1.0, ndotl);
                #endif

                return color;
            }
            ENDHLSL
        }
    }
}
