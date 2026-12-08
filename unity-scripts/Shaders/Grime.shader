// 汚し付きの石・金属。面に沿った座標のしみ・縦の垂れ・足元の暗がり・苔・すすで、のっぺりした色に使用感を出す。
// 影・提灯の光・霧は他の地面や壁と同じ計算（Meadow.hlsl）。
Shader "NONO/Grime"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Dirt ("Dirt", Range(0, 1.5)) = 1
        _Moss ("Moss", Range(0, 1)) = 0.3
        _Rust ("Rust", Range(0, 1)) = 0
        _MossH ("Moss height", Float) = 1.5
        _DetailTex ("Detail", 2D) = "gray" {}
        _DetailAmt ("Detail amount", Range(0, 1)) = 0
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
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Dirt; float _Moss; float _Rust; float _MossH; float _DetailAmt;
            CBUFFER_END
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + float2(1, 1)), f.x), f.y); }
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; float3 posOS : TEXCOORD4; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.uv = IN.uv; o.posOS = IN.positionOS.xyz;
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).rgb * _Tint.rgb;
                float3 n = IN.normalWS; n = dot(n, n) > 1e-6 ? normalize(n) : float3(0, 1, 0); // 法線がゼロでも NaN にしない
                // 回転する歯車でも汚れが回らないよう、ワールド座標ではなくオブジェクト座標を使う
                float3 q = IN.posOS * 2.3;
                float2 g = abs(n.y) > 0.7 ? q.xz : float2(q.x + q.z, q.y);
                half3 det = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, g * 0.45).rgb; // 石の細かい模様（色は元のまま、明暗だけ重ねる）
                albedo *= lerp(1.0, saturate(dot(det, half3(0.33, 0.33, 0.33)) * 1.9), _DetailAmt);
                float blot = vn(g * 0.9) * 0.6 + vn(g * 2.9 + 11.0) * 0.4;
                float streak = vn(float2(g.x * 6.0, g.y * 0.5 + 3.0));
                float lowK = saturate(1.0 - IN.positionWS.y / 0.8);
                float dirt = saturate((blot - 0.38) * 1.9) * 0.55 + saturate((streak - 0.55) * 2.4) * 0.35;
                albedo *= 1.0 - dirt * 0.62 * _Dirt;
                albedo *= 1.0 - lowK * 0.35 * _Dirt;
                float moss = saturate((vn(g * 1.7 + 5.0) - 0.45) * 3.0) * saturate(1.0 - IN.positionWS.y / _MossH) * _Moss;
                albedo = lerp(albedo, albedo * half3(0.55, 0.9, 0.45), moss * 0.7);
                float rust = saturate((vn(g * 3.3 + 21.0) - 0.5) * 3.5) * _Rust;
                albedo = lerp(albedo, half3(0.36, 0.17, 0.08) * (0.7 + 0.5 * vn(g * 9.0)), rust * 0.8);
                albedo *= 0.84 + 0.32 * vn(g * 13.0);
                return MeadowLight(IN.positionWS, IN.positionHCS, n, albedo, IN.fog);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
    FallBack Off
}
