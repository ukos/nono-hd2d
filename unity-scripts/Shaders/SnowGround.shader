// 雪原・森の地面・荒れ地の地面。雪の画像（色と凹凸）を2つの大きさで重ね、頂点色 b で踏み固めた道を暗く混ぜる。
// 低い夕日で凹凸の陰が出て、ところどころ雪の粒がきらめく。
Shader "NONO/SnowGround"
{
    Properties
    {
        _SnowMap ("Snow", 2D) = "white" {}
        _SnowNormal ("Snow Normal (linear)", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1.7, 1.7, 1.8, 1)
        _PathTint ("Trampled path", Color) = (0.70, 0.70, 0.80, 1)
        _Sparkle ("Sparkle (snow)", Range(0, 1)) = 1
        _Soft ("Soft (ふかふか)", Range(0, 1)) = 0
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

            TEXTURE2D(_SnowMap); SAMPLER(sampler_SnowMap);
            TEXTURE2D(_SnowNormal); SAMPLER(sampler_SnowNormal);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _PathTint;
                float _Sparkle, _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half path : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.path = IN.color.b;
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz;
                half3 big = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, p / 3.4).rgb;
                half3 small = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, p / 0.97 + 0.31).rgb;
                half3 albedo = big * (0.55 + 0.9 * dot(small, half3(0.3, 0.55, 0.15))) * _Tint.rgb;
                // 踏み固めた道：青みの灰色に沈める
                albedo = lerp(albedo, albedo * _PathTint.rgb, IN.path);

                float2 bumpA = SAMPLE_TEXTURE2D(_SnowNormal, sampler_SnowNormal, p / 3.4).rg * 2.0 - 1.0;
                float2 bumpB = SAMPLE_TEXTURE2D(_SnowNormal, sampler_SnowNormal, p / 0.97 + 0.31).rg * 2.0 - 1.0;
                float3 normal = normalize(IN.normalWS + float3(bumpA.x * 0.7 + bumpB.x * 0.25, 0.0, bumpA.y * 0.7 + bumpB.y * 0.25));
                // ふかふか：細かい凹凸と明暗の差を抑え、陰を明るくして、ふちに空の色をうっすら乗せる
                half grey = dot(albedo, half3(0.3, 0.55, 0.15));
                albedo = lerp(albedo, grey.xxx * (_Tint.rgb / max(0.001, dot(_Tint.rgb, half3(0.3, 0.55, 0.15)))), 0.8 * _Soft);
                albedo = lerp(albedo, _Tint.rgb * 0.78, 0.55 * _Soft); // 元画像の足跡のような模様を弱める
                normal = normalize(lerp(normal, normalize(IN.normalWS), 0.8 * _Soft));
                half4 color = MeadowLight(IN.positionWS, IN.positionHCS, normal, albedo, IN.fog);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half rim = pow(saturate(1.0 - dot(normalize(IN.normalWS), viewDir)), 2.5);
                color.rgb += _Soft * (albedo * 0.14 + rim * half3(0.20, 0.23, 0.32)) * (1.0 - IN.fog * 0.0);

                // 雪の粒のきらめき
                float2 cell = floor(p * 46.0);
                float h = Hash(cell);
                half spark = step(0.9925, h) * (0.5 + 0.5 * sin(_Time.y * 2.6 + h * 80.0));
                color.rgb += _Sparkle * spark * half3(1.0, 0.93, 0.85) * 0.9 * (1.0 - IN.fog * 0.0);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
