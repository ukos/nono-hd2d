// 終末の大地の毒の池。紫と緑がゆっくり渦を巻く。霧には従う。
Shader "NONO/Toxic"
{
    Properties
    {
        _A ("Purple", Color) = (0.30, 0.08, 0.42, 1)
        _B ("Green", Color) = (0.24, 0.55, 0.22, 1)
        _Rim ("Rim", Color) = (0.05, 0.035, 0.04, 1)
        _Fade ("Edge fade (水の縁を透明にする)", Range(0, 1)) = 0
        _Glow ("Glow (光る筋の強さ)", Range(0, 1)) = 1
        _Foam ("Foam (水際の泡)", Range(0, 1)) = 0
        _Soft ("Soft edge depth (水際のぼかし幅 m)", Range(0.05, 1.0)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _A, _B, _Rim;
                float _Fade, _Glow, _Foam, _Soft;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.uv = IN.uv;
                o.fog = ComputeFogFactor(o.positionHCS.z);
                return o;
            }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz * 0.9;
                float t = _Time.y * 0.25;
                float2 w = float2(N(p + t), N(p * 1.3 - t)) - 0.5;
                float n = N(p * 1.7 + w * 2.2 + t) * 0.6 + N(p * 4.0 - w * 3.0 - t * 1.6) * 0.4;
                half3 c = lerp(_A.rgb, _B.rgb, smoothstep(0.35, 0.75, n));
                c += _B.rgb * pow(smoothstep(0.55, 0.9, n), 3) * 0.6 * _Glow;       // 緑の光る筋
                // 岸に近いほど暗い泥の色に沈める（円盤は窪みより大きく、岸は地面の下に隠れる）
                float r = length(IN.uv * 2 - 1);
                float rim = smoothstep(0.46, 0.64, r + (N(p * 2.5) - 0.5) * 0.16);
                c = lerp(c * 0.8, _Rim.rgb, rim * (1.0 - _Fade));
                float alpha = lerp(1.0, 1.0 - smoothstep(0.30, 0.52, r + (N(p * 2.5) - 0.5) * 0.14), _Fade);
                // 水際：地面との深さの差で、浅いほど透明にし、きわに泡を立てる（くっきりした線を出さない）
                float2 suv = IN.positionHCS.xy / _ScaledScreenParams.xy;
                float diff = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams) - LinearEyeDepth(IN.positionHCS.z, _ZBufferParams);
                float soft = smoothstep(0.0, _Soft, diff);
                float foamBand = (1.0 - smoothstep(0.0, _Soft * 0.8, diff)) * smoothstep(0.35, 0.7, N(p * 5.0 + t * 2.0) + (N(p * 11.0 - t * 3.0) - 0.5) * 0.4);
                c = lerp(c, half3(0.88, 0.94, 0.95), saturate(foamBand * _Foam * 1.6));
                alpha *= lerp(0.0, 1.0, soft);
                alpha = max(alpha, saturate(foamBand * _Foam) * 0.85 * (1.0 - step(diff, 0.0)));
                c = MixFog(c, IN.fog);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
