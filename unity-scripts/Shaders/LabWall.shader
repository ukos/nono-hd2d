// 大迷宮の壁。レンガ張りで、カメラとプレイヤーの間に入る手前の壁は網目状に透けて、奥のキャラクターが見える。
Shader "NONO/LabWall"
{
    Properties
    {
        _MainTex ("Brick", 2D) = "white" {}
        _Tint ("Tint", Color) = (0.66, 0.69, 0.75, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Meadow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _LabPlayer; // x, z（スクリプトが毎フレーム設定）
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + float2(1, 1)), f.x), f.y); }
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.uv = IN.uv;
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float dz = IN.positionWS.z - _LabPlayer.y, dx = IN.positionWS.x - _LabPlayer.x;
                if (dz < -0.6 && dz > -6.4 && abs(dx) < 4.6)
                {
                    float d = frac(dot(IN.positionHCS.xy, float2(0.06711056, 0.00583715)));
                    d = frac(52.9829189 * d);
                    clip(d - 0.80); // 2割だけ残す
                }
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).rgb * _Tint.rgb;
                // 汚し：壁の面に沿った座標（x+z, y）で、しみ・縦の垂れ・足元の暗がりと苔・上端のすすを重ねる
                float2 g = float2(IN.positionWS.x + IN.positionWS.z, IN.positionWS.y);
                float blot = vn(g * float2(0.9, 1.1)) * 0.6 + vn(g * 2.7 + 11.0) * 0.4;
                float drip = vn(float2(g.x * 7.0, g.y * 0.55 + 3.0));
                float lowK = saturate(1.0 - g.y / 0.9);
                float topK = saturate((g.y - 1.9) / 0.7);
                float dirt = saturate((blot - 0.35) * 1.8) * 0.55 + saturate((drip - 0.55) * 2.4) * saturate(g.y / 2.6) * 0.5;
                albedo *= 1.0 - dirt * 0.65;
                albedo *= 1.0 - lowK * 0.5 - topK * 0.35;
                float moss = saturate((vn(g * float2(1.6, 2.2) + 5.0) - 0.42) * 3.0) * saturate(1.15 - g.y / 1.1);
                albedo = lerp(albedo, albedo * half3(0.55, 0.9, 0.45) + half3(0.0, 0.03, 0.0), moss * 0.75);
                float fine = vn(g * 14.0);
                albedo *= 0.82 + 0.36 * fine;
                float3 nn = IN.normalWS; nn = dot(nn, nn) > 1e-6 ? normalize(nn) : float3(0, 1, 0);
                return MeadowLight(IN.positionWS, IN.positionHCS, nn, albedo, IN.fog);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
