// 湖面シェーダー（URP）。lite 版の水面（WATER_FRAG）を移植したもの。
// lite は +Z が手前、Unity は -Z が手前なので、波の計算では Z を反転している。
Shader "NONO/LakeWater"
{
    Properties
    {
        _SunPos ("Sun Position", Vector) = (-11, 2.6, 22, 0)
        _BackTex ("Backdrop", 2D) = "gray" {}
        _BackRect ("Backdrop centerX, width, bottomY, height", Vector) = (6, 55, -0.5, 11)
        _BackZ ("Backdrop Z", Float) = 22
        _BackTint ("Backdrop Tint (linear)", Vector) = (1, 1, 1, 1)
        _FoamTex ("Foam Pattern", 2D) = "black" {}
        _ShoreZ ("Shore Z", Float) = 3.4
        _GlintColor ("Glint Color (linear)", Vector) = (1.0, 0.42, 0.13, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunPos, _GlintColor, _BackRect, _BackTint;
                float _ShoreZ, _BackZ;
            CBUFFER_END
            TEXTURE2D(_BackTex); SAMPLER(sampler_BackTex);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            // 水際の z（GrassField.cs の Shore.WaterLine と同じ式）
            float ShoreLine(float x)
            {
                return 3.45 + 0.2 * sin(x * 0.7) + 0.12 * sin(x * 1.9 + 1.3) + 0.05 * sin(x * 4.3);
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // 岸へ寄せる波（d は水際からの距離）。0〜1 の山
            float Breaker(float x, float d, float t)
            {
                float phase = d * 3.4 + t * 1.9 + Noise(float2(x * 0.45, t * 0.1)) * 4.0;
                float crest = pow(0.5 + 0.5 * sin(phase), 5.0);
                return crest * smoothstep(0.05, 0.5, d) * (1.0 - smoothstep(1.4, 3.0, d));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y;
                float d = wp.z - ShoreLine(wp.x);
                float open = smoothstep(0.5, 4.0, d); // 岸の近くは大きなうねりを消す
                float h = 0.018 * sin(dot(wp.xz, float2(0.35, -0.94)) * 1.7 + t * 1.1)
                        + 0.010 * sin(dot(wp.xz, float2(-0.62, -0.78)) * 2.9 + t * 1.5)
                        + 0.006 * sin(dot(wp.xz, float2(0.91, -0.41)) * 4.7 + t * 1.9);
                h *= open * (0.4 + 1.2 * Noise(wp.xz * 0.16 + t * 0.07));
                wp.y += h + Breaker(wp.x, d, t) * 0.022;
                OUT.positionWS = wp;
                OUT.positionHCS = TransformWorldToHClip(wp);
                return OUT;
            }

            void AddWave(inout float2 g, float2 p, float2 dir, float k, float speed, float amp)
            {
                g += amp * k * cos(dot(p, dir) * k + _Time.y * speed) * dir;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 wp = IN.positionWS;
                float t = _Time.y;
                float d = wp.z - ShoreLine(wp.x);

                // 風の当たる所と凪いだ所のむら。座標も歪ませて、模様が規則的に並ばないようにする
                float gust = smoothstep(0.25, 0.75, Noise(wp.xz * float2(0.11, 0.2) + float2(t * 0.06, t * 0.03)));
                float2 p = wp.xz + (float2(Noise(wp.xz * 0.6 + t * 0.08), Noise(wp.xz * 0.6 + 31.0 - t * 0.07)) - 0.5) * 0.9;
                float2 g = 0;
                AddWave(g, p, float2(0.35, -0.94), 1.7, 1.1, 0.018);
                AddWave(g, p, float2(-0.62, -0.78), 2.9, 1.5, 0.010);
                AddWave(g, p, float2(0.91, -0.41), 4.7, 1.9, 0.005);
                float2 fine = 0;
                AddWave(fine, p, float2(-0.21, -0.98), 8.3, 2.6, 0.0028);
                AddWave(fine, p, float2(0.74, -0.67), 12.9, 3.2, 0.0016);
                AddWave(fine, p, float2(-0.88, -0.47), 19.1, 3.9, 0.0009);
                // 遠くの細かい波はちらつくので弱める
                g += fine * lerp(0.4, 1.4, gust) * (1.0 - 0.65 * smoothstep(6.0, 18.0, d));
                float3 N = normalize(float3(-g.x * 0.75, 1.0, -g.y * 0.75));

                float3 V = normalize(_WorldSpaceCameraPos - wp);
                float3 L = normalize(_SunPos.xyz - wp);
                float3 R = reflect(-V, N);
                R.y = abs(R.y);
                float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(N, V)), 4.0);

                // 空と対岸の映り込み：反射した視線が背景の板に当たる所の色を読む
                float reach = max(_BackZ - wp.z, 0.0) / max(R.z, 0.05);
                float3 hit = wp + R * reach;
                float2 uv = float2((hit.x - _BackRect.x) / _BackRect.y + 0.5, saturate((hit.y - _BackRect.z) / _BackRect.w));
                half3 sky = SAMPLE_TEXTURE2D_LOD(_BackTex, sampler_BackTex, uv, 1.5).rgb * _BackTint.rgb;

                float3 deep = lerp(float3(0.015, 0.110, 0.330), float3(0.030, 0.210, 0.470), 1.0 - smoothstep(1.0, 7.0, d));
                sky *= float3(0.78, 0.92, 1.25); // 空の映り込みを青寄りに
                float3 col = lerp(deep, sky, saturate(fres * 1.8 + 0.30));

                // 夕日のきらめき：太陽の方角に帯ができ、その中で細かい光が瞬く
                float rl = max(dot(R, L), 0.0);
                float path = pow(saturate(dot(normalize(R.xz), normalize(L.xz))), 90.0);
                float twinkle = Noise(wp.xz * float2(9.0, 15.0) + float2(t * 1.3, -t * 0.9))
                              * Noise(wp.xz * float2(13.0, 21.0) - float2(t * 1.7, t * 0.6));
                float spark = smoothstep(0.50, 0.72, twinkle) * (1.0 - 0.5 * smoothstep(8.0, 18.0, d));
                col += _GlintColor.rgb * (path * (0.10 + 2.6 * spark) + pow(rl, 300.0) * 0.9);

                // 浅瀬は底の砂が透ける
                col = lerp(float3(0.20, 0.17, 0.10), col, smoothstep(0.0, 1.2, d));
                float alpha = lerp(0.15, 0.97, smoothstep(-0.05, 1.3, d));

                // 泡の模様の画像：水際の細い縁と、その沖に広がるレース、寄せ波の頭
                float surge = 0.08 * sin(t * 1.1 + wp.x * 0.6) + 0.03 * sin(t * 0.7 - wp.x * 1.7);
                float e = d - surge;
                float2 fuv = float2(wp.x, e) / 1.3;
                float lace = max(SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, fuv + float2(t * 0.008, t * 0.003)).r,
                                 SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, fuv * 1.7 + float2(0.37 - t * 0.006, t * 0.009)).r * 0.6);
                float reachOut = 0.42 + 0.3 * Noise(float2(wp.x * 1.1, t * 0.15));
                float foam = lace * (1.0 - smoothstep(reachOut * 0.35, reachOut, e));
                foam += (1.0 - smoothstep(0.015, 0.085, abs(e - 0.05))) * (0.45 + 0.55 * lace);
                foam += Breaker(wp.x, d, t) * lace * 0.5;
                foam = saturate(foam);
                col = lerp(col, float3(0.86, 0.76, 0.68), foam);
                alpha = max(alpha, foam * 0.9) * smoothstep(-0.12, 0.0, e);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
