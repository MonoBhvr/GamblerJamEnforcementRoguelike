Shader "Enforcement/NatureGrassTuft"
{
    Properties
    {
        _Sway("Sway", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/NatureZoneGrass.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Sway;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float tuftSeed : TEXCOORD3;
                float tuftTint : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float4x4 m = GetObjectToWorldMatrix();
                float3 origin = float3(m._m03, m._m13, m._m23);

                float edgeBand;
                float mask = NatureZoneMask(origin, edgeBand);
                float grow = smoothstep(0.3, 0.95, mask);

                float3 local = TransformObjectToWorld(input.positionOS.xyz) - origin;
                local *= grow;

                float t = input.uv.y;
                float phase = _Time.y * 1.7 + origin.x * 0.9 + origin.z * 0.7;
                float gust = sin(phase) * 0.7 + sin(phase * 2.3 + origin.z) * 0.3;
                float2 wind = float2(0.8, 0.45) * gust * _Sway * t * t * grow;

                float3 positionWS = origin + local;
                positionWS.xz += wind;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.tuftSeed = NatureZoneHash(origin.xz * 3.7);
                output.tuftTint = NatureZoneFbm(origin.xz * 0.35);
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float t = input.uv.y;
                float blade = input.uv.x;
                float variation = frac(blade * 7.0 + input.tuftSeed * 3.0);

                half3 root = half3(0.025, 0.09, 0.02);
                half3 mid = lerp(half3(0.10, 0.28, 0.05), half3(0.18, 0.36, 0.07), variation);
                half3 tip = lerp(half3(0.30, 0.50, 0.12), half3(0.52, 0.58, 0.17), saturate(input.tuftTint * 1.2 + variation * 0.4 - 0.3));

                half3 albedo = lerp(root, mid, smoothstep(0.0, 0.35, t));
                albedo = lerp(albedo, tip, smoothstep(0.35, 1.0, t));

                float3 normal = normalize(input.normalWS);
                if (!isFront)
                    normal = -normal;
                normal = normalize(lerp(normal, float3(0, 1, 0), 0.65));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half wrap = saturate(dot(normal, mainLight.direction) * 0.6 + 0.4);
                half3 ambient = max(SampleSH(normal), half3(0.18, 0.18, 0.18));
                half3 diffuse = mainLight.color * mainLight.distanceAttenuation * mainLight.shadowAttenuation * wrap;

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half back = pow(saturate(dot(viewDir, -mainLight.direction)), 3.0) * smoothstep(0.3, 1.0, t);
                half3 translucency = mainLight.color * mainLight.shadowAttenuation * back * 0.45 * half3(0.8, 1.0, 0.35);

                half occlusion = 0.35 + 0.65 * smoothstep(0.0, 0.5, t);
                half3 color = albedo * (diffuse + ambient) * occlusion + albedo * translucency;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
