// SF の工場の壁・天井・扉。鉄板の継ぎ目、びょう、さび、汚れのたれ、足元の警告の帯、光の線を描く。
// 柄はワールド座標で決めるので、板の形や UV に関係なく、隣の板と柄がつながる。
// 動く部品 (扉、爆発で飛ぶ壁) は、FactoryPatternAnchor が覚えた最初の位置で柄を決める。
Shader "Bomb/FactoryWall"
{
    Properties
    {
        [NoScaleOffset] _GrimeMap ("汚れの画像 (R 細かい / G 大きい / B 縦のたれ)", 2D) = "gray" {}
        _BaseColor ("鉄板の色", Color) = (0.3, 0.32, 0.36, 1)
        _RustColor ("さびの色", Color) = (0.27, 0.12, 0.05, 1)
        _RustAmount ("さびの量", Range(0, 1)) = 0
        _DirtAmount ("汚れの濃さ", Range(0, 1)) = 0
        _Metallic ("金属っぽさ", Range(0, 1)) = 0.4
        _PlateSize ("鉄板1枚の大きさ (m)", Float) = 2
        [Toggle] _HasStripe ("足元の警告の帯", Float) = 0
        _StripeColor ("帯の色", Color) = (0.75, 0.48, 0.05, 1)
        [HDR] _GlowColor ("光の線の色 (黒なら無し)", Color) = (0, 0, 0, 1)
        _GlowHeight ("光の線の高さ (m)", Float) = 3.4
        _GlowSpacing ("縦の光の線の間隔 (m、0 なら無し)", Float) = 0
        _PlateContrast ("鉄板ごとの明るさの差", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

        TEXTURE2D(_GrimeMap);
        SAMPLER(sampler_GrimeMap);

        TEXTURE2D_FLOAT(_FactoryRestMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _RustColor;
            float4 _StripeColor;
            float4 _GlowColor;
            float _RustAmount;
            float _DirtAmount;
            float _Metallic;
            float _PlateSize;
            float _HasStripe;
            float _GlowHeight;
            float _GlowSpacing;
            float _PlateContrast;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 patternPosition : TEXCOORD2;
            float3 patternNormal : TEXCOORD3;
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
            output.patternPosition = output.positionWS;
            output.patternNormal = output.normalWS;

            // 番号の付いた部品は、最初の位置の行列 (3行) を読む。横に並べる数は FactoryPatternAnchor と同じ 256。
            uint index = unity_RendererUserValue;

            if (index > 0)
            {
                uint2 pixel = uint2((index % 256) * 3, index / 256);
                float4 row0 = LOAD_TEXTURE2D_LOD(_FactoryRestMap, pixel, 0);
                float4 row1 = LOAD_TEXTURE2D_LOD(_FactoryRestMap, pixel + uint2(1, 0), 0);
                float4 row2 = LOAD_TEXTURE2D_LOD(_FactoryRestMap, pixel + uint2(2, 0), 0);
                float4 positionOS = float4(input.positionOS.xyz, 1.0);
                output.patternPosition = float3(dot(row0, positionOS), dot(row1, positionOS), dot(row2, positionOS));

                // 拡大率が縦横で違っても向きが正しくなるように、余因子行列で法線を変換する。
                output.patternNormal = input.normalOS.x * cross(float3(row0.y, row1.y, row2.y), float3(row0.z, row1.z, row2.z))
                    + input.normalOS.y * cross(float3(row0.z, row1.z, row2.z), float3(row0.x, row1.x, row2.x))
                    + input.normalOS.z * cross(float3(row0.x, row1.x, row2.x), float3(row0.y, row1.y, row2.y));
            }

            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 normal = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 position = input.patternPosition;
                float3 facing = abs(normalize(input.patternNormal));
                bool isFlat = facing.y > max(facing.x, facing.z) * 1.6;

                // 壁なら (横, 高さ)、床や天井なら (x, z) を柄の座標にする。
                float2 plane = isFlat ? position.xz : float2(facing.x > facing.z ? position.z : position.x + 31.0, position.y);

                float fine = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, plane / 5.0).r;
                float large = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, plane / 23.0 + 0.37).g;
                float streak = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, isFlat ? plane / 9.0 : float2(plane.x / 6.0, plane.y / 34.0 + 0.2)).b;

                float2 cell = plane / _PlateSize;
                float2 cellPosition = frac(cell);
                float2 toEdge = min(cellPosition, 1.0 - cellPosition) * _PlateSize;
                float edge = min(toEdge.x, toEdge.y);
                float pixel = max(fwidth(plane.x), fwidth(plane.y));
                float seam = (1.0 - smoothstep(0.012, 0.03 + pixel, edge)) * saturate(1.2 - pixel * 12.0);
                float seamDirt = 1.0 - smoothstep(0.0, 0.35, edge);

                // びょうは継ぎ目のすぐ内側に、鉄板1辺あたり5個。
                float spacing = _PlateSize / 5.0;
                float2 along = (frac(plane / spacing) - 0.5) * spacing;
                float2 rivetOffset = toEdge.x < toEdge.y ? float2(toEdge.x - 0.11, along.y) : float2(along.x, toEdge.y - 0.11);
                float rivet = (1.0 - smoothstep(0.02, 0.034 + pixel, length(rivetOffset))) * saturate(1.0 - pixel * 30.0);

                float foot = isFlat ? 0.0 : exp(-max(position.y, 0.0) * 0.9);

                float3 color = _BaseColor.rgb * lerp(1.0, 0.72 + 0.55 * fine, _DirtAmount) * (1.0 + _PlateContrast * (Hash(floor(cell) + 3.0) - 0.5) * 2.0);
                color *= lerp(1.0, 0.55 + 0.75 * large, _DirtAmount);

                float rust = saturate((streak * 0.7 + large * 0.6 + seamDirt * 0.2 + foot * 0.22 - 1.0 + _RustAmount) * 3.0) * step(0.001, _RustAmount);
                rust *= 0.5 + 0.8 * fine;

                if (_HasStripe > 0.5 && !isFlat && position.y > 0.15 && position.y < 0.75)
                {
                    float isColored = step(0.5, frac((plane.x + position.y) / 0.9));
                    float paint = lerp(1.0, smoothstep(0.3, 0.46, fine * 0.8 + large * 0.3), _DirtAmount);
                    color = lerp(color, isColored > 0.5 ? _StripeColor.rgb : float3(0.03, 0.03, 0.03), paint * 0.92);
                    rust *= 0.6;
                }

                color = lerp(color, _RustColor.rgb * (0.6 + 0.8 * fine), rust);
                color *= 1.0 - 0.6 * seam;
                color *= 1.0 - 0.4 * foot * _DirtAmount;
                color *= 1.0 - saturate(streak * 1.6 - 0.85) * _DirtAmount * 0.6;
                color = lerp(color, color * 1.7 + 0.01, rivet * 0.7);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color;
                surface.metallic = _Metallic * (1.0 - rust);
                surface.smoothness = 0.55 * (1.0 - rust) * lerp(1.0, 0.5 + 0.7 * fine, _DirtAmount);
                surface.occlusion = 1.0 - 0.4 * seam;
                surface.alpha = 1.0;

                if (!isFlat)
                {
                    float distanceToLine = abs(position.y - _GlowHeight);
                    float isLit = step(0.12, frac(plane.x / 4.0));
                    float glow = smoothstep(0.065, 0.045, distanceToLine) * isLit + 0.02 * exp(-distanceToLine * 1.5);

                    // 足元の細い線と、線より下を縦に走る線
                    glow += smoothstep(0.035, 0.02, abs(position.y - 0.32));

                    if (_GlowSpacing > 0.0)
                    {
                        float side = abs(frac(plane.x / _GlowSpacing) - 0.5) * _GlowSpacing;
                        float distanceToSide = abs(side - 0.45);
                        float isBelow = step(0.32, position.y) * step(position.y, _GlowHeight);
                        glow += (smoothstep(0.045, 0.028, distanceToSide) + 0.02 * exp(-distanceToSide * 2.0)) * isBelow;
                    }

                    surface.emission = _GlowColor.rgb * min(glow, 1.0);
                }
                else if (_GlowSpacing > 0.0)
                {
                    // 天井には、同じ間隔で照明の帯を通す。
                    float distanceToLamp = abs(frac(plane.x / _GlowSpacing) - 0.5) * _GlowSpacing;
                    float lamp = smoothstep(0.1, 0.08, distanceToLamp) * step(0.25, frac(plane.y / 4.0));
                    surface.emission = _GlowColor.rgb * (lamp + 0.02 * exp(-distanceToLamp * 1.2));
                }

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = normal;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI = SampleSH(normal);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);

                return half4(UniversalFragmentPBR(lighting, surface).rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            Varyings VertShadow(Attributes input)
            {
                Varyings output = Vert(input);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - output.positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif

                output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, lightDirection));
                output.positionCS = ApplyShadowClamping(output.positionCS);
                return output;
            }

            half4 FragShadow(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth

            half4 FragDepth(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormals

            half4 FragNormals(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                return half4(normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0), 0.0);
            }
            ENDHLSL
        }
    }
}
