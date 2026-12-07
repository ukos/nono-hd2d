// 紅蓮の火山の岩。暗い溶岩岩に、赤く光る割れ目が走る（世界座標のノイズ）。影と霧を受ける。
Shader "NONO/Magma"
{
    Properties
    {
        _Rock ("Rock", Color) = (0.24, 0.16, 0.14, 1)
        _Vein ("Vein", Color) = (1.0, 0.42, 0.08, 1)
        _Heat ("Heat", Range(0, 3)) = 1.3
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Rock, _Vein;
                float _Heat;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            float Hh(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Nn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hh(i), Hh(i + float2(1, 0)), f.x), lerp(Hh(i + float2(0, 1)), Hh(i + 1), f.x), f.y); }
            half4 frag(Varyings IN) : SV_Target
            {
                float3 p = IN.positionWS;
                float2 q = float2(p.x + p.y * 0.8, p.z + p.y * 0.6) * 1.5;
                float n = Nn(q) * 0.6 + Nn(q * 2.3 + 7.0) * 0.4;
                float vein = 1.0 - smoothstep(0.0, 0.032, abs(n - 0.5));
                float pulse = 0.8 + 0.2 * sin(_Time.y * 1.6 + n * 12.0);
                half3 albedo = _Rock.rgb * (0.7 + 0.8 * Nn(q * 0.7 + 3.0));
                float3 nn = IN.normalWS; nn = dot(nn, nn) > 1e-6 ? normalize(nn) : float3(0, 1, 0);
                half4 color = MeadowLight(p, IN.positionHCS, nn, albedo, IN.fog);
                color.rgb += _Vein.rgb * vein * _Heat * pulse * (1.0 - IN.fog * 0.5);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
