// 芝の葉。頂点色で塗り、アルファの量だけ風で揺らす。
Shader "NONO/Grass"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Meadow.hlsl"

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 color : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                float sway = sin(_Time.y * 1.7 + wp.x * 1.3 + wp.z * 0.9) * 0.025 + sin(_Time.y * 0.7 + wp.x * 0.35) * 0.015;
                wp.x += sway * IN.color.a;
                OUT.positionWS = wp;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.color = IN.color.rgb;
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 法線は真上にして、地面と同じ明るさにそろえる
                return MeadowLight(IN.positionWS, IN.positionHCS, float3(0, 1, 0), IN.color * GrassBalance, IN.fog);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
