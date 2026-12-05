// 地面。頂点色 r で草→砂、g で濡れた砂（暗く）を混ぜる。
Shader "NONO/ShoreGround"
{
    Properties
    {
        _GrassMap ("Grass", 2D) = "white" {}
        _SandMap ("Sand", 2D) = "white" {}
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half2 blend : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.blend = IN.color.rg;
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz;
                half3 grass = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, p / float2(2.14, 1.5)).rgb * GrassBalance;
                half3 sand = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, p / float2(1.9, 1.7)).rgb;
                // 砂は彩度を落として自然な色に寄せる
                sand = lerp(dot(sand, half3(0.3, 0.55, 0.15)).xxx, sand, 0.6) * 0.85;
                half3 albedo = lerp(grass, sand, smoothstep(0.1, 0.9, IN.blend.r));
                albedo *= lerp(1.0, 0.55, IN.blend.g);
                return MeadowLight(IN.positionWS, IN.positionHCS, normalize(IN.normalWS), albedo, IN.fog);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
