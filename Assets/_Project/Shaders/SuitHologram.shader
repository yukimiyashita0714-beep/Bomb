// 導入の起動画面のスーツ。形はうっすらと縁だけを見せ、発光の線は _RevealHeight の高さまで下から順に光らせる。
Shader "Bomb/SuitHologram"
{
    Properties
    {
        _BaseMap ("元の色の絵", 2D) = "white" {}
        _EmissionMap ("光る線の絵", 2D) = "black" {}
        [HDR] _LineColor ("線の色", Color) = (0.35, 1.6, 1.5, 1)
        _RimColor ("縁の色", Color) = (0.1, 0.45, 0.5, 1)
        _RimPower ("縁の細さ", Range(0.5, 8)) = 2.5
        _BodyStrength ("体の明るさ", Range(0, 1)) = 0.12
        _RevealHeight ("光っている高さ (m)", Float) = 0
        _ScanWidth ("光る境目の帯の太さ (m)", Range(0.005, 0.3)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _LineColor;
                half4 _RimColor;
                float _RimPower;
                float _BodyStrength;
                float _RevealHeight;
                float _ScanWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rim = pow(1 - saturate(abs(dot(normalize(input.normalWS), viewDirection))), _RimPower);
                float below = _RevealHeight - input.positionWS.y;
                float isLit = smoothstep(0, _ScanWidth, below);
                float scan = saturate(1 - abs(below) / _ScanWidth);

                half3 body = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BodyStrength;
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                half lineMask = max(emission.r, max(emission.g, emission.b));

                half3 color = (body + _RimColor.rgb * rim) * lerp(0.35, 1, isLit);
                color += _LineColor.rgb * (lineMask * isLit + scan * 0.35);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
