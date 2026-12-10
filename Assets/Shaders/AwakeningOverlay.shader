Shader "Enforcement/Awakening Overlay"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Effect("Effect", Vector) = (0, 0, 0, 0)
        [HideInInspector] _OutlineSettings("Outline Settings", Vector) = (0, 0, 0, 0)
        [HideInInspector] _OutlineEdgeColor("Outline Edge Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _OutlineInnerColor("Outline Inner Color", Color) = (0, 0, 0, 0)
        _RimColor("Rim Color", Color) = (1, 0.42, 0.12, 1)
        [HideInInspector] _StencilComp("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _ClipRect;
                half4 _RimColor;
                float4 _Effect;
                float4 _OutlineSettings;
                half4 _OutlineEdgeColor;
                half4 _OutlineInnerColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 spriteUVRect : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float4 spriteUVRect : TEXCOORD1;
                float2 positionUI : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.spriteUVRect = input.spriteUVRect;
                output.positionUI = input.positionOS.xy;
                output.color = input.color;
                return output;
            }

            half SpriteAlpha(float2 uv, float4 rect, float2 texel)
            {
                if (any(uv < rect.xy) || any(uv > rect.zw))
                    return 0;

                float2 inset = min(0.5 * texel, 0.5 * (rect.zw - rect.xy));
                uv = clamp(uv, rect.xy + inset, rect.zw - inset);
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, uv, 0).a;
            }

            half4 SpriteOutline(float2 uv, float4 rect, float2 texel)
            {
                float2 spritePixels = (rect.zw - rect.xy) / texel;
                float radius = clamp(min(spritePixels.x, spritePixels.y) * _OutlineSettings.x, 1.0, 8.0);
                float gradient = max(1.0, radius * _OutlineSettings.y);

                [loop]
                for (float distance = 1.0; distance <= ceil(radius); distance += 1.0)
                {
                    float2 dx = float2(distance * texel.x, 0);
                    float2 dy = float2(0, distance * texel.y);
                    float2 diagonal = round(distance * 0.70710678) * texel;
                    float2 antiDiagonal = float2(diagonal.x, -diagonal.y);
                    half neighbor = max(
                        max(SpriteAlpha(uv + dx, rect, texel), SpriteAlpha(uv - dx, rect, texel)),
                        max(SpriteAlpha(uv + dy, rect, texel), SpriteAlpha(uv - dy, rect, texel)));
                    neighbor = max(neighbor, max(
                        max(SpriteAlpha(uv + diagonal, rect, texel), SpriteAlpha(uv - diagonal, rect, texel)),
                        max(SpriteAlpha(uv + antiDiagonal, rect, texel), SpriteAlpha(uv - antiDiagonal, rect, texel))));

                    if (neighbor > 0.1)
                    {
                        float falloff = smoothstep(0.0, gradient, radius + 1.0 - distance);
                        half4 color = lerp(_OutlineInnerColor, _OutlineEdgeColor, saturate((distance - 1.0) / radius));
                        color.a *= saturate(neighbor * _OutlineSettings.z * falloff) * _Effect.w;
                        return color;
                    }
                }

                return 0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 rect = input.spriteUVRect;
                float2 texel = abs(_MainTex_TexelSize.xy);
                float2 uv = input.uv;

                if (_Effect.y > 0.0)
                {
                    float2 pixel = (uv - rect.xy) / texel;
                    float2 cell = floor(pixel / 5.0);
                    float threshold = frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
                    clip(lerp(0.08, 0.94, threshold) - _Effect.y);
                    float2 drift = round(float2(2.0 * threshold - 1.0, threshold) * (3.0 * _Effect.y));
                    if (any(floor((pixel - drift) / 5.0) != cell))
                        discard;
                    uv -= drift * texel;
                }

                half spriteAlpha = SpriteAlpha(uv, rect, texel);
                half alpha = spriteAlpha;
                half3 color = input.color.rgb;
                if (_Effect.x > 0.0 || _Effect.z > 0.0)
                {
                    float2 dx = float2(texel.x, 0);
                    float2 dy = float2(0, texel.y);
                    half adjacent = min(
                        min(SpriteAlpha(uv + dx, rect, texel), SpriteAlpha(uv - dx, rect, texel)),
                        min(SpriteAlpha(uv + dy, rect, texel), SpriteAlpha(uv - dy, rect, texel)));
                    half rim = saturate(alpha - adjacent);
                    color = lerp(color, _RimColor.rgb, rim * _Effect.x);
                    alpha = lerp(alpha, rim, _Effect.z);
                }

                if (_Effect.w > 0.0 && spriteAlpha < 1.0)
                {
                    half4 outline = SpriteOutline(uv, rect, texel);
                    half outlineAlpha = outline.a * (1.0 - spriteAlpha);
                    color = (color * alpha + outline.rgb * outlineAlpha) / max(alpha + outlineAlpha, 0.0001);
                    alpha += outlineAlpha;
                }

                alpha *= input.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, input.positionUI) * step(input.positionUI, _ClipRect.zw);
                alpha *= inside.x * inside.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
