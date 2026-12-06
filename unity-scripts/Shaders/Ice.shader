// 凍った湖。薄い青白い氷に、ひび割れの筋と流れる白い模様。霧には従う。
Shader "NONO/Ice"
{
    Properties { _A ("Deep", Color) = (0.55, 0.70, 0.88, 1) _B ("Frost", Color) = (0.92, 0.96, 1.0, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _A, _B;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.uv = IN.uv;
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz;
                float n = N(p * 0.8) * 0.6 + N(p * 2.6) * 0.4;
                // ひび割れ：ノイズの等高線を細い線にする
                float c1 = abs(N(p * 1.3 + 3.0) - 0.5), c2 = abs(N(p * 3.1 - 5.0) - 0.5);
                float crack = (1.0 - smoothstep(0.0, 0.025, c1)) + (1.0 - smoothstep(0.0, 0.018, c2)) * 0.6;
                half3 c = lerp(_A.rgb, _B.rgb, smoothstep(0.3, 0.8, n));
                c = lerp(c, half3(1, 1, 1), saturate(crack) * 0.55);
                c += half3(0.9, 0.7, 0.6) * pow(smoothstep(0.55, 0.9, N(p * 0.5 + _Time.y * 0.02)), 2) * 0.2;
                // 岸は雪に溶けるように明るく
                float r = length(IN.uv * 2 - 1);
                c = lerp(c, half3(0.88, 0.9, 0.98), smoothstep(0.86, 0.99, r + (N(p * 2.5) - 0.5) * 0.14));
                c = MixFog(c, IN.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
