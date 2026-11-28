Shader "Descent/Approach Path"
{
    Properties
    {
        [MainTexture] _BaseMap ("Dash mask", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _NearClipMetres ("Camera clearance (m)", Float) = 20
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Dash cutout", Float) = 0
        _AlphaToMask ("Alpha to coverage", Float) = 1
        _Cutoff ("Dash cutoff", Range(0,1)) = .5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            AlphaToMask [_AlphaToMask]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _NearClipMetres;
                float _Cutoff, _AlphaClip, _AlphaToMask;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                half fog : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color * _BaseColor;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // A ribbon crossing the pilot's eye otherwise expands into a screen-sized wedge.
                // Clip fragments per rendering camera; keep the full mathematical path and dash phase.
                clip(-TransformWorldToView(input.positionWS).z - _NearClipMetres);
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * input.color;
                #if defined(_ALPHATEST_ON)
                    clip(color.a - _Cutoff);
                #endif
                return half4(MixFog(color.rgb, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
