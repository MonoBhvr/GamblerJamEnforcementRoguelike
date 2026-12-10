Shader "Custom/BillBoardFlat"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Pivot("Pivot (XY, Local Units)", Vector) = (0, 0, 0, 0)
        _CameraPush("Depth Bias (Meters)", Range(0, 3)) = 0.25
        _Tilt("Tilt To Camera", Range(0, 1)) = 0.5
        _AspectFix("Aspect Fix", Range(0, 1)) = 1
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest+1"
            "RenderPipeline" = "UniversalPipeline"
            "DisableBatching" = "True"
        }

        HLSLINCLUDE
        #define BILLBOARD_FLAT
        #include "BillBoardPasses.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Stencil { Ref 8 ReadMask 8 WriteMask 8 Comp Always Pass Replace }
            Cull Off
            ZWrite On
            ZTest LEqual
            Offset 0, -1

            HLSLPROGRAM
            #pragma vertex BillboardVertex
            #pragma target 4.5
            #pragma fragment BillboardLitFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "BillBoardLit.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Offset 0, -1
            ColorMask R

            HLSLPROGRAM
            #pragma vertex BillboardVertex
            #pragma fragment BillboardDepthFragment
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Offset 0, -1

            HLSLPROGRAM
            #pragma vertex BillboardVertex
            #pragma fragment BillboardDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex BillboardShadowVertex
            #pragma fragment BillboardShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
    }
}
