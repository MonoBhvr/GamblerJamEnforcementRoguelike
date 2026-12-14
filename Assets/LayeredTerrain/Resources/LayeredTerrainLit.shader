Shader "Enforcement/Layered Terrain"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.35
        [Toggle(_NORMALMAP)] _UseNormalMap("Normal Mapping", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [Toggle(_EMISSION)] _UseEmission("Emission", Float) = 0
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _TerrainAtlas("Terrain Atlas", 2D) = "white" {}
        _TerrainAtlasCount("Terrain Atlas Count", Float) = 0
        _TerrainAtlasCells("Terrain Atlas Cells", Vector) = (1, 1, 0, 0)
        _TerrainSeed("Terrain Seed", Float) = 0
        [ToggleUI] _TerrainFlipVariation("Flip Tiles", Float) = 1
        _TerrainCutoff("Terrain Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _Surface("__surface", Float) = 0
        [HideInInspector] _Cull("__cull", Float) = 2
        [HideInInspector] _Cutoff("__cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "HybridForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment HybridFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma skip_variants LIGHTMAP_ON DYNAMICLIGHTMAP_ON LIGHTMAP_SHADOW_MIXING SHADOWS_SHADOWMASK DIRLIGHTMAP_COMBINED _SCREEN_SPACE_OCCLUSION _ADDITIONAL_LIGHT_SHADOWS _REFLECTION_PROBE_BLENDING _REFLECTION_PROBE_BOX_PROJECTION _REFLECTION_PROBE_ATLAS _MAIN_LIGHT_SHADOWS_SCREEN _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH PROBE_VOLUMES_L1 PROBE_VOLUMES_L2

            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #define _SPECULARHIGHLIGHTS_OFF 1
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Assets/ExAsset/HybridLighting/Shaders/HybridVisibility.hlsl"
            #include "Assets/Shaders/NatureZoneGrass.hlsl"
            #include "Assets/Shaders/Carpet.hlsl"
            #include "Assets/Shaders/OcclusionHole.hlsl"

            TEXTURE2D(_TerrainAtlas);
            SAMPLER(sampler_TerrainAtlas);

            float _TerrainAtlasCount;
            float4 _TerrainAtlasCells;
            float4 _TerrainAtlas_TexelSize;
            float _TerrainSeed;
            float _TerrainFlipVariation;
            float _TerrainCutoff;

            uint TerrainHash(int2 cell, uint seed)
            {
                uint h = (uint)cell.x * 1973u + (uint)cell.y * 9277u + seed * 26699u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                h *= 0x27d4eb2du;
                h ^= h >> 16;
                return h;
            }

            float2 TerrainTiledUV(float2 uv, uint count, float2 cells, uint seed)
            {
                int2 cell = (int2)floor(uv);
                float2 fraction = frac(uv);
                uint h = 0u;
                if (count > 1u || _TerrainFlipVariation > 0.5)
                    h = TerrainHash(cell, seed);
                uint index = h % count;
                if (_TerrainFlipVariation > 0.5 && (h & 1u) != 0u)
                    fraction.x = 1.0 - fraction.x;
                if (_TerrainFlipVariation > 0.5 && (h & 2u) != 0u)
                    fraction.y = 1.0 - fraction.y;
                float2 size = 1.0 / cells;
                float2 origin = float2((float)(index % (uint)cells.x), (float)(index / (uint)cells.x)) * size;
                float2 inset = _TerrainAtlas_TexelSize.xy * 0.5;
                return clamp(origin + fraction * size, origin + inset, origin + size - inset);
            }

            half4 HybridFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                OcclusionHoleClip(input.positionWS, input.positionCS.xy);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                if (_TerrainAtlasCount > 0.5)
                {
                    float2 terrainUV = (input.uv - _BaseMap_ST.zw) / max(_BaseMap_ST.xy, 0.0001);
                    float2 atlasUV = TerrainTiledUV(terrainUV, (uint)_TerrainAtlasCount,
                        _TerrainAtlasCells.xy, (uint)_TerrainSeed);
                    half4 tiled = SAMPLE_TEXTURE2D(_TerrainAtlas, sampler_TerrainAtlas, atlasUV);
                    clip(tiled.a - _TerrainCutoff);
                    surface.albedo = tiled.rgb * _BaseColor.rgb;
                }
                surface.metallic = 0;
                surface.smoothness = 0;
                surface.albedo = NatureZoneApply(input.positionWS, input.normalWS, surface.albedo);
                surface.albedo = CarpetApply(input.positionWS, input.normalWS, surface.albedo);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                half4 color = UniversalFragmentPBR(data, surface);

                if (_HybridActive != 0)
                {
                    BRDFData brdf;
                    InitializeBRDFData(surface, brdf);
                    float debugVisibility = 0;
                    uint receivers = 0;
                    float3 origin = data.positionWS + normalize(input.normalWS) * _HybridBias;
                    int tileAddress = HybridGetTileAddress(GetNormalizedScreenSpaceUV(input.positionCS));
                    if (_HybridDebug == 3)
                    {
                        uint occupied = 0;
                        [loop] for (int batch = 0; batch < _HybridLightCount; batch += 32)
                            occupied += countbits(HybridGetTileMask(tileAddress, batch >> 5));
                        return half4(((float)occupied / max(1, _HybridLightCount)).xxx, 1);
                    }
                    [loop] for (int batch = 0; batch < _HybridLightCount; batch += 32)
                    {
                        uint candidates = HybridGetTileMask(tileAddress, batch >> 5);
                        [loop] while (candidates != 0)
                        {
                            int i = batch + firstbitlow(candidates);
                            candidates &= candidates - 1;
                            if (i >= _HybridLightCount)
                                break;
                            HybridLightData light = _HybridLights[i];
                            float3 direction, radiance;
                            float distance;
                            if (!HybridSampleLight(light, origin, direction, distance, radiance) ||
                                dot(data.normalWS, direction) <= 0)
                                continue;
                            float visibility = HybridVisibility(light, origin, direction, distance,
                                true, _HybridSoft != 0, _HybridDebug == 2, i);
                            if (_HybridDebug != 0)
                            {
                                debugVisibility += visibility;
                                receivers++;
                            }
                            else
                                color.rgb += LightingPhysicallyBased(brdf, radiance, direction, visibility,
                                    data.normalWS, data.viewDirectionWS);
                        }
                    }
                    if (_HybridDebug != 0)
                        return half4((debugVisibility / max(1u, receivers)).xxx, 1);
                }
                return half4(MixFog(color.rgb, data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
    FallBack "Universal Render Pipeline/Lit"
}
