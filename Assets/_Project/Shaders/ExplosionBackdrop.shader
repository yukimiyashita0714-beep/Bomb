// 最後の爆発のあいだだけ使う背景 (スカイボックス)。
// 建物だけを切り抜いたように見せるため、外は暗い単色と、下に広がる方眼の線だけにする。
Shader "Bomb/ExplosionBackdrop"
{
    Properties
    {
        _BottomColor ("下の色", Color) = (0.11, 0.19, 0.27, 1)
        _TopColor ("上の色", Color) = (0.15, 0.27, 0.36, 1)
        _LineColor ("線の色", Color) = (0.25, 0.6, 0.74, 1)
        _LineStrength ("線の濃さ", Range(0, 1)) = 0.6
        _GridHeight ("方眼の高さ (m)", Float) = -14
        _CellSize ("細い線の間隔 (m)", Float) = 10
        _BoldCellSize ("太い線の間隔 (m)", Float) = 50
        _FadeDistance ("線が消えていく距離 (m)", Float) = 285
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BottomColor;
                half4 _TopColor;
                half4 _LineColor;
                float _LineStrength;
                float _GridHeight;
                float _CellSize;
                float _BoldCellSize;
                float _FadeDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            // 線の上なら 1。width は画面での太さ (ピクセル)。
            float GridLine(float2 position, float width)
            {
                float2 pixel = max(fwidth(position), 1e-5);
                float2 distanceInPixels = abs(frac(position - 0.5) - 0.5) / pixel;
                // 線の間隔が画面で細かくなりすぎる所は、ちらつくので消す。
                float2 visible = saturate(1.5 - pixel * 4.0);
                float2 lines = saturate(width - distanceInPixels) * visible;
                return max(lines.x, lines.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float3 color = lerp(_BottomColor.rgb, _TopColor.rgb, saturate(direction.y * 0.5 + 0.5));

                // カメラから見た線の向きと、方眼の面が交わる所を求める。
                float cameraHeight = _WorldSpaceCameraPos.y - _GridHeight;
                float travel = cameraHeight / max(-direction.y, 1e-4);
                float2 position = (_WorldSpaceCameraPos + direction * travel).xz;
                float grid = GridLine(position / _CellSize, 1.2) * 0.55 + GridLine(position / _BoldCellSize, 1.8);
                float visible = step(direction.y, -0.002) * step(0.0, cameraHeight) * exp(-travel / _FadeDistance);
                color = lerp(color, _LineColor.rgb, saturate(grid) * visible * _LineStrength);

                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
