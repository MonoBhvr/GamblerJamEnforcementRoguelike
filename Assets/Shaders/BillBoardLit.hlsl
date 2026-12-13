#ifndef ENFORCEMENT_BILLBOARD_LIT_INCLUDED
#define ENFORCEMENT_BILLBOARD_LIT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/ExAsset/HybridLighting/Shaders/HybridVisibility.hlsl"
#include "Assets/Shaders/OcclusionHole.hlsl"

half4 BillboardLitFragment(BillboardVaryings input, out float depth : SV_Depth) : SV_Target
{
    OcclusionHoleClip(input.positionWS, input.positionCS.xy);
    depth = GetBillboardDepth(input.depthClip);
    half4 albedo = SampleBillboard(input.uv);

    SurfaceData surface = (SurfaceData)0;
    surface.alpha = albedo.a;
    surface.albedo = albedo.rgb;
    surface.occlusion = 1;
    surface.specular = 0;
    surface.normalTS = half3(0, 0, 1);

    InputData data = (InputData)0;
    data.positionWS = input.positionWS;
    data.positionCS = input.positionCS;
    data.normalWS = normalize(input.normalWS + float3(0, 0.45, 0));
    data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    data.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), ComputeFogFactor(input.positionCS.z));
    data.bakedGI = SampleSH(data.normalWS);
    data.shadowMask = half4(1, 1, 1, 1);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        data.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #endif
    half4 color = UniversalFragmentPBR(data, surface);

    if (_HybridActive != 0)
    {
        BRDFData brdf;
        InitializeBRDFData(surface, brdf);
        float3 origin = data.positionWS + data.normalWS * _HybridBias;
        int tile = HybridGetTileAddress(data.normalizedScreenSpaceUV);
        [loop] for (int batch = 0; batch < _HybridLightCount; batch += 32)
        {
            uint candidates = HybridGetTileMask(tile, batch >> 5);
            [loop] while (candidates != 0u)
            {
                int index = batch + firstbitlow(candidates);
                candidates &= candidates - 1;
                if (index >= _HybridLightCount)
                    break;
                HybridLightData light = _HybridLights[index];
                float3 direction, radiance;
                float distance;
                if (!HybridSampleLight(light, origin, direction, distance, radiance) ||
                    dot(data.normalWS, direction) <= 0)
                    continue;

                float visibility = HybridVisibility(light, origin, direction, distance,
                    true, _HybridSoft != 0, false, index);
                color.rgb += LightingPhysicallyBased(brdf, radiance, direction, visibility,
                    data.normalWS, data.viewDirectionWS);
            }
        }
    }
    return half4(MixFog(color.rgb, data.fogCoord), 1);
}

#endif
