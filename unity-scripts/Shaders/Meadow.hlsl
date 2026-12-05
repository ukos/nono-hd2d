// 地面と芝で共通の陰影（URP Lit と同じ計算。影・提灯の光・霧を受ける）
#ifndef NONO_MEADOW_INCLUDED
#define NONO_MEADOW_INCLUDED

#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
#pragma multi_compile _ _ADDITIONAL_LIGHTS
#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
#pragma multi_compile_fragment _ _SHADOWS_SOFT
#pragma multi_compile_fog

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// 夕日のオレンジが当たっても緑に見えるように、草の色は赤を抑える
static const half3 GrassBalance = half3(0.72, 1.08, 1.05);

half4 MeadowLight(float3 positionWS, float4 positionCS, float3 normalWS, half3 albedo, half fogFactor)
{
    InputData input = (InputData)0;
    input.positionWS = positionWS;
    input.positionCS = positionCS;
    input.normalWS = normalWS;
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    input.shadowCoord = TransformWorldToShadowCoord(positionWS);
    input.fogCoord = fogFactor;
    input.bakedGI = SampleSH(normalWS);
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    input.shadowMask = half4(1, 1, 1, 1);

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.alpha = 1;
    surface.occlusion = 1;
    surface.specular = half3(0, 0, 0);

    half4 color = UniversalFragmentPBR(input, surface);
    color.rgb = MixFog(color.rgb, fogFactor);
    return color;
}

#endif
