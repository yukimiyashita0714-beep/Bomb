// 壁に描かれた組織のマーク (仮)。輪と逆三角形。_Wear を上げると塗装がはげた感じになる。
Shader "Bomb/FactoryEmblem"
{
    Properties
    {
        [NoScaleOffset] _GrimeMap ("汚れの画像", 2D) = "gray" {}
        _BaseColor ("マークの色", Color) = (0.75, 0.9, 1, 1)
        _Wear ("塗装のはげ", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrimeMap);
            SAMPLER(sampler_GrimeMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Wear;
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
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            // 下向きの正三角形のふちまでの距離 (中はマイナス)。
            float Triangle(float2 position, float size)
            {
                const float Root3 = 1.7320508;
                position.y = -position.y;
                position.x = abs(position.x) - size;
                position.y += size / Root3;

                if (position.x + Root3 * position.y > 0.0)
                {
                    position = float2(position.x - Root3 * position.y, -Root3 * position.x - position.y) * 0.5;
                }

                position.x -= clamp(position.x, -2.0 * size, 0.0);
                return -length(position) * sign(position.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 position = input.uv - 0.5;
                float ring = abs(length(position) - 0.42) - 0.035;
                float outline = abs(Triangle(position, 0.27)) - 0.028;
                float slit = max(abs(position.x) - 0.03, abs(position.y - 0.03) - 0.11);
                float grime = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, input.uv * 0.6).r;

                clip(-min(min(ring, outline), slit));
                clip(grime - 0.36 * _Wear);

                float3 normal = normalize(input.normalWS);
                Light light = GetMainLight();
                float3 lighting = SampleSH(normal) + light.color * saturate(dot(normal, light.direction)) + 0.25;
                return half4(_BaseColor.rgb * lighting * lerp(1.0, 0.6 + 0.6 * grime, _Wear), 1.0);
            }
            ENDHLSL
        }
    }
}
