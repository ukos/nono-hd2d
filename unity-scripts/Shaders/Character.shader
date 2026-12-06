// キャラ（2D スプライト）を背景の光になじませる。地面や木と同じ「太陽・影・提灯の光・霧」を受けて、
// 夕日の色、木の影、霧のかすみが体にものる。元の絵の色が潰れないよう、光の効き方は _Blend で弱めてある。
Shader "NONO/Character"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Blend ("Blend (なじませ)", Range(0, 1)) = 0.65
        _Lift ("Lift (明るさの底上げ)", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Meadow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Blend, _Lift;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half4 color : COLOR; half fog : TEXCOORD2; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                o.color = IN.color;
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * IN.color;
                clip(tex.a - 0.004);
                // カメラのほうを向いた面として光を受ける（少し上向き＝空の光も入る）
                float3 toCam = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float3 n = normalize(toCam * 0.8 + float3(0, 0.6, 0));
                half3 lit = MeadowLight(IN.positionWS, IN.positionHCS, n, half3(0.8, 0.8, 0.8), IN.fog).rgb; // 「白い物がここでどんな色に見えるか」
                half3 light = lerp(half3(1, 1, 1), lit * 1.25 + _Lift, _Blend);
                return half4(tex.rgb * light, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
