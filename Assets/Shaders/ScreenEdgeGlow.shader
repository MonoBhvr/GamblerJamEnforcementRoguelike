Shader "Hidden/Enforcement/Screen Edge Glow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Screen Edge Glow"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One One
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _EdgeGlowParameters;
            float4 _EdgeGlowAspect;
            float4 _EdgeGlowOuterColor;
            float4 _EdgeGlowInnerColor;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 edgeDistance = min(input.uv, 1.0 - input.uv) * _EdgeGlowAspect.xy;
                float distance = min(edgeDistance.x, edgeDistance.y);
                float thickness = _EdgeGlowParameters.x;
                float gradientWidth = max(thickness * _EdgeGlowParameters.y, fwidth(distance));
                float falloff = smoothstep(0.0, max(gradientWidth, 1e-6), thickness - distance);
                float3 color = lerp(_EdgeGlowOuterColor.rgb, _EdgeGlowInnerColor.rgb, saturate(distance / thickness));
                return float4(color * (_EdgeGlowParameters.z * falloff), 0.0);
            }
            ENDHLSL
        }
    }
}
