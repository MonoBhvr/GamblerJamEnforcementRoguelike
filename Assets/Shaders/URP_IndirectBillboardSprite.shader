Shader "Enforcement/Indirect Billboard Sprite"
{
    Properties
    {
        _AlphaCutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _TintColor("Tint", Color) = (0.4, 0.75, 1, 1)
        _CameraPush("Depth Bias (Meters)", Range(0, 3)) = 0.25
        [HideInInspector] _SrcBlend("Src Blend", Float) = 1
        [HideInInspector] _DstBlend("Dst Blend", Float) = 0
        [HideInInspector] _ZWriteMode("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
        #include "UnityIndirect.cginc"

        CBUFFER_START(UnityPerMaterial)
            half _AlphaCutoff;
            half4 _TintColor;
            float _CameraPush;
        CBUFFER_END

        TEXTURE2D_ARRAY(_SpriteAtlas);
        SAMPLER(sampler_SpriteAtlas);
        float _GlobalTime;
        float3 _MainCamRight;
        float3 _MainCamBillboardUp;
        float2 _MainCamFwdXZ;
        float2 _MainCamRightXZ;
        float3 _LightDirection;
        float3 _LightPosition;

        struct SpriteInstanceData
        {
            float3 worldPos;
            float scale;
            float2 facingDir;
            float stateStartTime;
            uint packedMeta;
            uint color;
        };

        struct AnimClipMeta
        {
            uint textureSlice;
            uint frameCount;
            float fps;
            uint flags;
            float2 cellUVSize;
            float2 baseUVOffset;
            uint colsPerRow;
            uint dirRowStride;
        };

        StructuredBuffer<SpriteInstanceData> _InstanceBuffer;
        StructuredBuffer<AnimClipMeta> _ClipLutBuffer;

        struct Attributes
        {
            float3 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            uint instanceID : SV_InstanceID;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
            nointerpolation uint slice : TEXCOORD2;
            nointerpolation uint flags : TEXCOORD3;
            half fogFactor : TEXCOORD4;
            float2 depthClip : TEXCOORD5;
            nointerpolation uint color : TEXCOORD6;
        };

        struct AlphaVaryings
        {
            float4 positionCS : SV_POSITION;
            #if !defined(_TEMPORARY_RECTANGLES)
            float2 uv : TEXCOORD0;
            nointerpolation uint slice : TEXCOORD1;
            #endif
            float2 depthClip : TEXCOORD2;
        };

        float3 BillboardNormal()
        {
            return normalize(cross(_MainCamBillboardUp, _MainCamRight));
        }

        void EvaluateBillboard(Attributes input, out float3 positionWS, out float3 uprightWS, out float2 uv, out uint slice,
            out uint flags, out uint color)
        {
            InitIndirectDrawArgs(0);
            SpriteInstanceData sprite = _InstanceBuffer[GetIndirectInstanceID(input.instanceID)];
            flags = sprite.packedMeta >> 24;
            color = sprite.color;
            uv = 0;
            slice = 0;
            #if !defined(_TEMPORARY_RECTANGLES)
            AnimClipMeta meta = _ClipLutBuffer[sprite.packedMeta & 65535u];
            float speed = float((sprite.packedMeta >> 16) & 255u) * (4.0 / 255.0);
            float elapsed = max(0.0, _GlobalTime - sprite.stateStartTime) * speed;

            uint direction = 0u;
            bool flipX = false;
            if ((meta.flags & 2u) != 0u)
            {
                float forward = dot(sprite.facingDir, _MainCamFwdXZ);
                float right = dot(sprite.facingDir, _MainCamRightXZ);
                if (abs(forward) >= abs(right))
                    direction = forward > 0.0 ? 2u : 0u;
                else if (right >= 0.0)
                    direction = 3u;
                else
                {
                    flipX = (meta.flags & 4u) != 0u;
                    direction = flipX ? 3u : 1u;
                }
            }

            if ((meta.flags & 8u) != 0u)
                flipX = dot(sprite.facingDir, _MainCamRightXZ) < 0.0;

            float rawFrame = floor(elapsed * meta.fps);
            uint frame = (meta.flags & 1u) != 0u
                ? (uint)fmod(rawFrame, float(meta.frameCount))
                : (uint)min(rawFrame, float(meta.frameCount - 1u));
            uint cell = meta.dirRowStride == 0u ? frame + direction * meta.frameCount : frame;
            uint column = cell % meta.colsPerRow;
            uint row = cell / meta.colsPerRow + direction * meta.dirRowStride;
            float2 quadUV = float2(flipX ? 1.0 - input.uv.x : input.uv.x, input.uv.y);
            uv = meta.baseUVOffset + (float2(column, row) + quadUV) * meta.cellUVSize;
            slice = meta.textureSlice;
            #else
            if ((flags & 4u) != 0u)
                input.positionOS.x *= 0.815;
            #endif
            positionWS = sprite.worldPos + sprite.scale *
                (_MainCamRight * input.positionOS.x + _MainCamBillboardUp * input.positionOS.y);
            uprightWS = sprite.worldPos + sprite.scale *
                (_MainCamRight * input.positionOS.x + float3(0, 1, 0) * input.positionOS.y);
        }

        float2 GetBillboardDepthClip(float3 uprightWS, float3 positionWS)
        {
            float3 toCamera = unity_OrthoParams.w > 0.5 ? -GetViewForwardDir()
                : SafeNormalize(GetCameraPositionWS() - positionWS);
            return TransformWorldToHClip(uprightWS + toCamera * _CameraPush).zw;
        }

        float GetBillboardDepth(float2 depthClip)
        {
            float depth = depthClip.x / max(depthClip.y, 1e-5);
            #if !UNITY_REVERSED_Z
                depth = (depth - UNITY_NEAR_CLIP_VALUE) / (1.0 - UNITY_NEAR_CLIP_VALUE);
            #endif
            return saturate(depth);
        }

        Varyings BillboardVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            float3 uprightWS;
            EvaluateBillboard(input, output.positionWS, uprightWS, output.uv, output.slice, output.flags, output.color);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.depthClip = GetBillboardDepthClip(uprightWS, output.positionWS);
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        AlphaVaryings AlphaBillboardVertex(Attributes input)
        {
            AlphaVaryings output = (AlphaVaryings)0;
            float3 positionWS;
            float3 uprightWS;
            float2 uv;
            uint slice;
            uint flags;
            uint color;
            EvaluateBillboard(input, positionWS, uprightWS, uv, slice, flags, color);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.depthClip = GetBillboardDepthClip(uprightWS, positionWS);
            #if !defined(_TEMPORARY_RECTANGLES)
            output.uv = uv;
            output.slice = slice;
            #endif
            return output;
        }

        half4 SampleSprite(Varyings input)
        {
            #if defined(_TEMPORARY_RECTANGLES)
            return half4(1, 1, 1, 1);
            #else
            half4 albedo = SAMPLE_TEXTURE2D_ARRAY_LOD(_SpriteAtlas, sampler_SpriteAtlas, input.uv, input.slice, 0);
            clip(albedo.a - _AlphaCutoff);
            return albedo;
            #endif
        }

        void ClipSpriteAlpha(AlphaVaryings input)
        {
            #if !defined(_TEMPORARY_RECTANGLES)
            half alpha = SAMPLE_TEXTURE2D_ARRAY_LOD(_SpriteAtlas, sampler_SpriteAtlas, input.uv, input.slice, 0).a;
            clip(alpha - _AlphaCutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Stencil { Ref 8 ReadMask 8 WriteMask 8 Comp Always Pass Replace }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWriteMode]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _ _GHOST_BLEND
            #pragma multi_compile_local _ _TEMPORARY_RECTANGLES
            #pragma vertex BillboardVertex
            #pragma fragment SpriteFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Assets/ExAsset/HybridLighting/Shaders/HybridVisibility.hlsl"

            half4 SpriteFragment(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                depth = GetBillboardDepth(input.depthClip);
                #if defined(_TEMPORARY_RECTANGLES)
                half3 color = (input.flags & 4u) != 0u ? half3(0.08, 0.88, 1) :
                    (input.flags & 2u) != 0u ? half3(1, 0.73, 0.22) : half3(0.92, 0.27, 0.34);
                return half4(color, 1);
                #else
                half4 albedo = SampleSprite(input);
                half ghostAlpha = 1.0h;
                SurfaceData surface = (SurfaceData)0;
                surface.alpha = albedo.a;
                surface.albedo = (input.flags & 2u) != 0u ? albedo.rgb * _TintColor.rgb : albedo.rgb;
                surface.emission = (input.flags & 1u) != 0u ? half3(1, 1, 1) : half3(0, 0, 0);
                if ((input.flags & 8u) != 0u)
                {
                    half3 overlay = half3(input.color & 255u, (input.color >> 8) & 255u, (input.color >> 16) & 255u) / 255.0h;
                    half strength = half(input.color >> 24) / 255.0h;
                    #if defined(_GHOST_BLEND)
                    ghostAlpha = strength;
                    strength = 1.0h;
                    #endif
                    surface.albedo = lerp(surface.albedo, overlay, strength);
                    surface.emission += overlay * strength * 0.6h;
                }
                surface.occlusion = 1;
                surface.specular = 0;
                surface.normalTS = half3(0, 0, 1);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(BillboardNormal() + float3(0, 0.45, 0));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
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
                return half4(MixFog(color.rgb, data.fogCoord), ghostAlpha);
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _ _TEMPORARY_RECTANGLES
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            AlphaVaryings ShadowVertex(Attributes input)
            {
                AlphaVaryings output = (AlphaVaryings)0;
                float3 positionWS;
                float3 uprightWS;
                float2 uv;
                uint slice;
                uint flags;
                uint color;
                EvaluateBillboard(input, positionWS, uprightWS, uv, slice, flags, color);
                positionWS = uprightWS;
                float3 normal = normalize(cross(_MainCamRight, float3(0, 1, 0)));
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction = SafeNormalize(_LightPosition - positionWS);
                #else
                    float3 direction = _LightDirection;
                #endif
                normal *= dot(normal, direction) < 0.0 ? -1.0 : 1.0;
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(
                    ApplyShadowBias(positionWS, normal, direction)));
                #if !defined(_TEMPORARY_RECTANGLES)
                output.uv = uv;
                output.slice = slice;
                #endif
                return output;
            }

            half4 ShadowFragment(AlphaVaryings input) : SV_Target
            {
                ClipSpriteAlpha(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _ _TEMPORARY_RECTANGLES
            #pragma vertex AlphaBillboardVertex
            #pragma fragment DepthFragment

            half DepthFragment(AlphaVaryings input, out float depth : SV_Depth) : SV_Target
            {
                ClipSpriteAlpha(input);
                depth = GetBillboardDepth(input.depthClip);
                return depth;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local _ _TEMPORARY_RECTANGLES
            #pragma vertex AlphaBillboardVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 DepthNormalsFragment(AlphaVaryings input, out float depth : SV_Depth) : SV_Target
            {
                ClipSpriteAlpha(input);
                depth = GetBillboardDepth(input.depthClip);
                float3 normal = normalize(BillboardNormal() + float3(0, 0.45, 0));
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(normal) * 0.5 + 0.5)), 0);
                #else
                    return half4(normal, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
