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

            float4 _GrassWalker; // nono の位置（GrassField が毎フレーム設定する）

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 color : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                float sway = sin(_Time.y * 1.7 + wp.x * 1.3 + wp.z * 0.9) * 0.045 + sin(_Time.y * 0.7 + wp.x * 0.35) * 0.03;
                wp.x += sway * IN.color.a;
                // 足元の草は外へ倒して、nono が埋もれないようにする
                float2 away = wp.xz - _GrassWalker.xz;
                float push = saturate(1.0 - length(away) / 0.5) * IN.color.a;
                wp.xz += normalize(away + 0.001) * push * 0.12;
                wp.y -= push * 0.18;
                OUT.positionWS = wp;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.color = SRGBToLinear(IN.color.rgb);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fog = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 法線は地面の傾きを使い、起伏が明暗で分かるようにする
                return MeadowLight(IN.positionWS, IN.positionHCS, normalize(IN.normalWS), IN.color * GrassBalance, IN.fog);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
