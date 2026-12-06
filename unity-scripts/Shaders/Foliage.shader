// 木と茂み。夕日が奥から当たっても手前側が黒くつぶれないように、
// 光を裏へ回り込ませ、葉は透けた光を足す。
Shader "NONO/Foliage"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.28
        _Leaf ("Leaf (0=幹, 1=葉)", Range(0, 1)) = 1
        _Snow ("Snow (0=なし, 1=雪をかぶる)", Range(0, 1)) = 0
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Cutoff, _Leaf, _Cull, _Snow;
        CBUFFER_END
        // 立体的なむら（葉の茂みごとの明暗）
        float Hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
        float Noise3(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y);
            float b = lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + 1), f.x), f.y);
            return lerp(a, b, f.z);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                float3 N = normalize(IN.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 N0 = N;
                // 葉は1枚ごとの向きをならして、まだらな明暗を抑える
                N = normalize(lerp(N, N * 0.45 + float3(0.0, 0.75, -0.45), _Leaf));

                // 雪：上を向いた面（と葉の上側）に積もる。場所ごとにむらを付け、葉は全体にうっすら霜が付く
                half clump = smoothstep(0.3, 0.72, Noise3(IN.positionWS * 1.7));
                half3 snowColor = half3(0.86, 0.90, 1.0);
                half upward = lerp(N0.y, N0.y * 0.5 + 0.3, _Leaf) + (Noise3(IN.positionWS * 3.1 + 7.0) - 0.5) * 0.55;
                half cover = _Snow * smoothstep(0.32, 0.62, upward);
                albedo = lerp(albedo, snowColor, saturate(cover + _Snow * _Leaf * 0.22 * clump));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                Light sun = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                // 夕日の橙を少し白に寄せて、葉の緑が黄土色にならないようにする
                half3 sunColor = lerp(sun.color, dot(sun.color, half3(0.3, 0.55, 0.15)).xxx, 0.35);
                half shadow = lerp(0.55, 1.0, sun.shadowAttenuation);
                half wrap = saturate((dot(N, sun.direction) + 0.7) / 1.7);

                // 手前側から返る弱い光（空と湖の照り返し）
                half front = saturate(dot(N, normalize(float3(0.25, 0.45, -0.85))));
                half3 light = sunColor * wrap * shadow * 0.8
                            + SampleSH(N) * 0.85
                            + half3(0.16, 0.16, 0.19) * front;
                // 茂みの塊ごとに明暗を付けて奥行きを出す。明るい塊は夕日の色を少し帯びる
                half3 shade = lerp(half3(0.55, 0.60, 0.70), half3(1.28, 1.14, 0.90), clump);
                half3 color = albedo * light * lerp(1.0, shade, _Leaf * (1.0 - 0.5 * _Snow));

                // 逆光で葉が透ける
                half back = pow(saturate(dot(-V, sun.direction) * 0.5 + 0.5), 3.0);
                color += _Leaf * albedo * half3(0.75, 0.95, 0.30) * sunColor * back * shadow * (0.2 + 0.8 * clump) * 0.7;

                color = MixFog(color, IN.fog);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                OUT.uv = IN.uv;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
