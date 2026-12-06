// 氷河の結晶と氷の神殿。半透明で、ふちが明るく、面ごとにきらめく。霧には従う。
Shader "NONO/Crystal"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.10, 0.30, 0.78, 1)
        _Light ("Light", Color) = (0.80, 0.95, 1.0, 1)
        _Glow ("Glow", Range(0, 2)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Light;
                float _Glow;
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
            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float rim = pow(1.0 - abs(dot(n, v)), 2.0);
                float facet = saturate(dot(n, normalize(float3(0.35, 0.8, -0.45))) * 0.5 + 0.5);
                float tw = 0.5 + 0.5 * sin(_Time.y * 1.7 + dot(n, float3(7.1, 3.3, 5.2)) * 6.0);
                half3 c = lerp(_Deep.rgb, _Light.rgb, saturate(0.05 + rim * 0.8 + facet * 0.35));
                c += _Light.rgb * _Glow * (0.25 + 0.35 * tw * facet);
                float a = lerp(0.66, 0.95, saturate(rim + facet * 0.25));
                c = MixFog(c, IN.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
