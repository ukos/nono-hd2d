// 地面。頂点色 r で草→砂、g で濡れた砂（暗く）を混ぜる。
Shader "NONO/ShoreGround"
{
    Properties
    {
        _GrassMap ("Grass", 2D) = "white" {}
        _SandMap ("Sand", 2D) = "white" {}
        _SandNormal ("Sand Normal (linear)", 2D) = "bump" {}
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

            TEXTURE2D(_GrassMap); SAMPLER(sampler_GrassMap);
            TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
            TEXTURE2D(_SandNormal); SAMPLER(sampler_SandNormal);
            CBUFFER_START(UnityPerMaterial)
                float _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 blend : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.blend = IN.color.rgb;
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz;
                half3 grass = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, p / float2(2.14, 1.5)).rgb * GrassBalance;
                half3 sand = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, p / 1.8).rgb;
                float2 bump = SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal, p / 1.8).rg * 2.0 - 1.0;
                // 素材は赤土寄りなので、色味を抜いて明るい砂の色にする
                sand = dot(sand, half3(0.3, 0.55, 0.15)) * half3(1.42, 1.30, 1.02);
                // 土がのぞく所は茶色の地肌
                half3 soil = dot(sand, half3(0.3, 0.55, 0.15)) * half3(0.62, 0.42, 0.25);
                grass = lerp(grass, soil, IN.blend.b);
                half3 albedo = lerp(grass, sand, smoothstep(0.1, 0.9, IN.blend.r));
                albedo *= lerp(1.0, 0.55, IN.blend.g);
                // 砂と土の所は凹凸を付ける（低い夕日で小石の陰が出る）
                float rough = max(smoothstep(0.1, 0.9, IN.blend.r), IN.blend.b);
                float3 normal = normalize(IN.normalWS + float3(bump.x, 0.0, bump.y) * lerp(1.4, 0.55, _Soft) * rough);
                // ふかふか：砂の粒の凹凸を抑えて、明るくやわらかい陰にする
                albedo = lerp(albedo, albedo * half3(1.12, 1.08, 1.0) + 0.05, _Soft * rough);
                half4 color = MeadowLight(IN.positionWS, IN.positionHCS, normal, albedo, IN.fog);
                half rim = pow(saturate(1.0 - dot(normalize(IN.normalWS), GetWorldSpaceNormalizeViewDir(IN.positionWS))), 2.5);
                color.rgb += _Soft * rough * (albedo * 0.10 + rim * half3(0.16, 0.15, 0.12));
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
