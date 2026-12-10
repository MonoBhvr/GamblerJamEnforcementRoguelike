Shader "Enforcement/DroppedItemGlow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _Core ("Core Size", Range(0.05, 0.9)) = 0.32
        _Softness ("Halo Falloff", Range(0.5, 6)) = 2.2
        [Toggle] _Trail ("Trail Mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Core;
                half _Softness;
                half _Trail;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_Trail > 0.5)
                {
                    half edge = saturate(1.0 - abs(input.uv.y - 0.5) * 2.0);
                    half ta = pow(edge, 1.6) * input.color.a * _Color.a * 0.45;
                    return half4(_Color.rgb * input.color.rgb, ta);
                }
                float d = length(input.uv - 0.5) * 2.0;
                half core = smoothstep(_Core, _Core * 0.55, d);
                half halo = pow(saturate(1.0 - d), _Softness) * 0.3;
                half a = saturate(core * 0.55 + halo);
                half3 rgb = lerp(_Color.rgb, half3(1, 1, 1), core * 0.15);
                half4 tint = input.color;
                return half4(rgb * tint.rgb * 0.7, a * _Color.a * tint.a);
            }
            ENDHLSL
        }
    }
}
