// 壊せないブロックの、光って透けるガラスの面。
// 枠は M_Block (URP Lit) が描き、ここでは枠の内側だけを描く。裏側の面も描くので、奥の面まで透けて見える。
Shader "Bomb/BlockGlass"
{
    Properties
    {
        [NoScaleOffset] _GlassMap ("ガラスの画像 (R ガラスの範囲 / G ふちの光)", 2D) = "white" {}
        _TintColor ("ガラスの色", Color) = (0.42, 0.95, 0.1, 1)
        _TintAmount ("色の濃さ", Range(0, 1)) = 0.12
        _Transparency ("透け具合 (1 で完全に透ける)", Range(0, 1)) = 0.6
        [HDR] _GlowColor ("光の色", Color) = (0.55, 1, 0.08, 1)
        _EdgeGlow ("ふちの光の強さ", Range(0, 4)) = 1.4
        _GridGlow ("格子の光の強さ (0 なら無し)", Range(0, 2)) = 0
        _GridCount ("1枚の柄に入る格子の数", Float) = 12
        _Reflection ("映り込みの強さ", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }

            // 出力の rgb は足す光、a は後ろの景色を残す割合。
            Blend One SrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GlassMap);
            SAMPLER(sampler_GlassMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _GlowColor;
                float _TintAmount;
                float _Transparency;
                float _EdgeGlow;
                float _GridGlow;
                float _GridCount;
                float _Reflection;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float2 glass = SAMPLE_TEXTURE2D(_GlassMap, sampler_GlassMap, input.uv).rg;
                float range = glass.r;
                clip(range - 0.02);

                float3 normal = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);

                // 奥の面は、手前の面より光を弱くする。
                float depthFade = isFrontFace ? 1.0 : 0.55;
                float3 light = _TintColor.rgb * _TintAmount;
                light += _GlowColor.rgb * glass.g * _EdgeGlow * depthFade;

                float2 cell = input.uv * _GridCount;
                float2 width = max(fwidth(cell), 0.0001);
                float2 toLine = abs(frac(cell - 0.5) - 0.5);
                float2 lines = 1.0 - smoothstep(0.03, 0.03 + width * 1.5, toLine);

                // 遠くて格子が細かくなりすぎる所では、ちらつかないように消す。
                float gridFade = saturate(1.5 - max(width.x, width.y) * 3.0);
                light += _GlowColor.rgb * max(lines.x, lines.y) * _GridGlow * gridFade * depthFade;

                float3 reflection = GlossyEnvironmentReflection(reflect(-view, normal), 0.12, 1.0);
                light += reflection * (0.04 + 0.6 * fresnel) * _Reflection * depthFade;

                float remaining = lerp(_Transparency, _Transparency * 0.6, fresnel);
                return half4(light * range, lerp(1.0, remaining, range));
            }
            ENDHLSL
        }
    }
}
