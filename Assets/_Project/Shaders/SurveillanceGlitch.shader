// 監視カメラの映像の乱れ。画面の横ずれ・色ずれ・色あせだけを受け持つ。
// 砂嵐や走査線は SurveillanceNoise.shader で上に重ねる。
Shader "Bomb/SurveillanceGlitch"
{
    Properties
    {
        _Tear ("横ずれの強さ", Range(0, 1)) = 0
        _ColorShift ("色ずれの幅 (画面の幅に対する割合)", Range(0, 0.05)) = 0.001
        _Mono ("色あせの強さ", Range(0, 1)) = 0
        _Tint ("色あせたときの色", Color) = (0.8, 1, 0.9, 1)
        _Gain ("明るさの倍率", Range(0.5, 3)) = 1
        _NoiseTime ("時間 (止まった時間でも動く)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "SurveillanceGlitch"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Tear;
            float _ColorShift;
            float _Mono;
            float4 _Tint;
            float _Gain;
            float _NoiseTime;

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // 太さの違う横帯を、決まった間隔でランダムに左右へずらす
            float BandShift(float y, float bandCount, float tick)
            {
                float band = floor(y * bandCount);
                float isShifted = step(Hash(float2(band, tick + 7.0)), _Tear * 0.8);
                return (Hash(float2(band, tick)) - 0.5) * isShifted;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float tick = floor(_NoiseTime * 24.0);

                float shift = BandShift(uv.y, 9.0, tick) * 0.16 + BandShift(uv.y + 0.013, 46.0, tick + 31.0) * 0.07;

                // 1 本ごとの細かいふるえ
                shift += (Hash(float2(floor(uv.y * 360.0), tick)) - 0.5) * (0.0006 + 0.012 * _Tear);

                // ゆっくり下がっていくゆがみの帯
                float roll = uv.y - 1.2 + frac(_NoiseTime * 0.22) * 1.4;
                shift += exp(-roll * roll * 900.0) * (0.003 + 0.05 * _Tear) * step(0.0001, _Mono + _Tear);

                uv.x += shift * saturate(_Mono + _Tear * 4.0);

                float split = _ColorShift * (1.0 + 7.0 * _Tear);
                float3 color;
                color.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(split, 0)).r;
                color.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).g;
                color.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(split, 0)).b;

                // 明るすぎる光の色が白く飛ばないように、画面に出せる明るさに収めてから色あせさせる
                color = saturate(color);
                float3 faded = dot(color, float3(0.299, 0.587, 0.114)) * _Tint.rgb;
                color = lerp(color, faded, _Mono) * _Gain;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
