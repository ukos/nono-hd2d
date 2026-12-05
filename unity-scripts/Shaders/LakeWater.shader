// 湖面シェーダー（URP）。lite 版の水面（WATER_FRAG）を移植したもの。
// lite は +Z が手前、Unity は -Z が手前なので、波の計算では Z を反転している。
Shader "NONO/LakeWater"
{
    Properties
    {
        _SunPos ("Sun Position", Vector) = (-11, 3.15, 33, 0)
        _ShoreZ ("Shore Z", Float) = 3.4
        _GlintColor ("Glint Color (linear)", Vector) = (1.0, 0.42, 0.13, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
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

            CBUFFER_START(UnityPerMaterial)
                float4 _SunPos, _GlintColor;
                float _ShoreZ;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            // 4方向の波の勾配から水面の法線を作る（p は lite 座標系の xz）
            float3 WaveNormal(float2 p, float t)
            {
                float2 g = 0;
                g += 0.30 * 2.1 * cos(dot(p, float2(0.96, 0.29)) * 2.1 + t * 1.15) * float2(0.96, 0.29);
                g += 0.20 * 3.7 * cos(dot(p, float2(-0.57, 0.82)) * 3.7 + t * 1.65) * float2(-0.57, 0.82);
                g += 0.09 * 7.9 * cos(dot(p, float2(0.37, -0.93)) * 7.9 + t * 2.6) * float2(0.37, -0.93);
                g += 0.045 * 13.7 * cos(dot(p, float2(0.86, -0.51)) * 13.7 + t * 3.4) * float2(0.86, -0.51);
                return normalize(float3(-g.x * 0.32, 1.0, g.y * 0.32)); // Z は Unity 向きに反転
            }

            // 水際の z（GrassField.cs の Shore.WaterLine と同じ式）
            float ShoreLine(float x)
            {
                return 3.45 + 0.2 * sin(x * 0.7) + 0.12 * sin(x * 1.9 + 1.3) + 0.05 * sin(x * 4.3);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 wp = IN.positionWS;
                float dist = saturate((wp.z - _ShoreZ) / 34.0);
                float3 N = WaveNormal(float2(wp.x, -wp.z), _Time.y);
                float3 V = normalize(_WorldSpaceCameraPos - wp);
                float3 L = normalize(_SunPos.xyz - wp);
                float fres = pow(1.0 - max(V.y, 0.0), 3.0);
                fres = lerp(0.18, 1.0, fres);
                float3 col = lerp(float3(0.030, 0.155, 0.205), float3(0.125, 0.185, 0.325), saturate(dist * 0.45 + fres * 0.6));
                col *= 0.94 + 0.06 * N.y;
                float3 R = reflect(-V, N);
                float rl = max(dot(R, L), 0.0);
                float column = pow(rl, 20.0) * 0.55;
                float glit = pow(rl, 260.0) * 3.2;
                float glit2 = pow(rl, 60.0) * 0.5 * (0.5 + 0.5 * N.x * 8.0);
                col += _GlintColor.rgb * (column + glit + max(glit2, 0.0)) * (0.35 + dist * 0.65);
                col += float3(0.65, 0.75, 0.8) * pow(rl, 90.0) * 0.25 * fres;
                // 浅瀬は底の砂が透け、深くなるほど水の色になる
                float d = wp.z - ShoreLine(wp.x); // 水際からの距離（沖が正）
                float ripple = 0.035 * sin(wp.x * 9.0 + _Time.y * 2.0) + 0.02 * sin(wp.x * 23.0 - _Time.y * 3.1);
                col = lerp(float3(0.16, 0.13, 0.07), col, smoothstep(0.0, 1.5, d));
                float alpha = lerp(0.12, 0.96, smoothstep(-0.05, 1.3, d));
                // 寄せては返す泡：水際の細い線と、少し沖の薄い線
                float surge = 0.07 * sin(_Time.y * 1.3 + wp.x * 0.6);
                float broken = saturate(0.6 + 0.6 * sin(wp.x * 5.7 + sin(wp.x * 1.7) * 3.0));
                float foam = (1.0 - smoothstep(0.0, 0.07, abs(d - 0.04 - surge - ripple))) * (0.35 + 0.65 * broken);
                foam += (1.0 - smoothstep(0.0, 0.05, abs(d - 0.42 - surge * 2.0 - ripple))) * 0.3 * broken;
                col = lerp(col, float3(0.75, 0.66, 0.58), saturate(foam));
                alpha = max(alpha, saturate(foam) * 0.85) * smoothstep(-0.12, 0.0, d - surge);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
