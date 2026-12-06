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
                return MeadowLight(IN.positionWS, IN.positionHCS, normalize(IN.normalWS), albedo, IN.fog);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
