// 監視カメラの砂嵐・走査線・周辺減光。UI の RawImage に貼って、画面の一番手前に重ねる。
// _Amount が 1 で画面が完全に隠れ、_Amount と _View が 0 なら何も残らない。
Shader "Bomb/SurveillanceNoise"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Amount ("砂嵐の濃さ", Range(0, 1)) = 0
        _View ("監視カメラの画面らしさ (走査線・周辺減光)", Range(0, 1)) = 0
        _GrainRows ("砂嵐の粒の細かさ (縦の数)", Range(100, 1080)) = 360
        _StaticColor ("砂嵐の色", Color) = (0.86, 1, 0.95, 1)
        _StaticBrightness ("砂嵐の明るさ", Range(0, 1)) = 0.5
        _ScanlineStrength ("走査線の濃さ", Range(0, 1)) = 0.28
        _VignetteStrength ("周辺減光の濃さ", Range(0, 1)) = 0.75
        _GrainStrength ("映像にのせる粒の濃さ", Range(0, 1)) = 0.12
        _NoiseTime ("時間 (止まった時間でも動く)", Float) = 0
        _Aspect ("画面の横と縦の比", Float) = 1.777
        _LinePixels ("走査線の間隔 (ピクセル)", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Amount;
            float _View;
            float _GrainRows;
            float4 _StaticColor;
            float _StaticBrightness;
            float _ScanlineStrength;
            float _VignetteStrength;
            float _GrainStrength;
            float _NoiseTime;
            float _Aspect;
            float _LinePixels;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float SmoothRow(float y, float seed)
            {
                float cell = floor(y);
                float ratio = smoothstep(0.0, 1.0, frac(y));
                return lerp(Hash(float2(cell, seed)), Hash(float2(cell + 1.0, seed)), ratio);
            }

            float4 Frag(Interpolators input) : SV_Target
            {
                float2 uv = input.uv;
                float tick = floor(_NoiseTime * 30.0);
                float slowTick = floor(_NoiseTime * 12.0);

                // 砂嵐の粒。少し横長にして、テレビの砂嵐に近づける
                float2 cell = floor(uv * float2(_GrainRows * _Aspect * 0.55, _GrainRows));
                float grain = Hash(cell + float2(tick * 17.0, tick * 31.0));

                // 横に流れる明るさのむらと、白い筋
                float rowLight = SmoothRow(uv.y * 14.0 + _NoiseTime * 9.0, slowTick) * 0.6 + SmoothRow(uv.y * 60.0, tick) * 0.4;
                float streak = step(0.985, Hash(float2(cell.y, tick + 3.0))) * step(0.35, Hash(float2(floor(cell.x / 40.0), cell.y + tick)));
                float light = grain * grain * (0.35 + 0.95 * rowLight) + streak * 0.35;
                float3 staticColor = light * _StaticBrightness * 1.6 * _StaticColor.rgb;

                // 横帯ごとに、消える早さを変える。濃さ 1 では全部が隠れ、0 では全部が消える
                float order = SmoothRow(uv.y * 7.0, slowTick + 11.0) * 0.55
                    + Hash(float2(floor(uv.y * 40.0), tick + 5.0)) * 0.2
                    + grain * 0.25;
                float staticAlpha = saturate(_Amount * 2.2 - order * 1.2);

                // 走査線と周辺減光は、映像を暗くするだけの重ね
                float scanline = step(0.5, frac(input.position.y / max(2.0, _LinePixels)));
                float2 centered = (uv - 0.5) * 2.0;
                float vignette = smoothstep(0.55, 1.75, dot(centered, centered)) * _VignetteStrength;
                float dark = 1.0 - (1.0 - scanline * _ScanlineStrength) * (1.0 - vignette);
                dark *= _View;

                float3 faintGrain = (grain - 0.35) * _GrainStrength * _View;

                float3 color = staticColor * staticAlpha * (1.0 - vignette * 0.6 * _View)
                    + max(0.0, faintGrain) * (1.0 - staticAlpha) * _StaticColor.rgb * 0.35;
                float alpha = 1.0 - (1.0 - staticAlpha) * (1.0 - dark);
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
