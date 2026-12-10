Shader "Enforcement/Pixel Swirl"
{
    Properties
    {
        [MainTexture] _MainTex("Sprite Texture", 2D) = "white" {}
        [MainColor] _Color("Tint", Color) = (1, 1, 1, 1)
        _Progress("Progress", Range(0, 1)) = 0
        _Center("Swirl Center", Vector) = (0.5, 0.5, 0, 0)
        _SwirlTurns("Swirl Turns", Float) = 1.5
        _SwirlPower("Swirl Falloff", Range(0.1, 8)) = 1.5
        _Pull("Pull To Center", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "RenderPipeline"="UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                half4 _Color;
                half _Progress;
                float4 _Center;
                half _SwirlTurns;
                half _SwirlPower;
                half _Pull;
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
                half4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float2 flip = unity_SpriteProps.xy;
                flip = (abs(flip.x) + abs(flip.y) > 0.0) ? flip : float2(1.0, 1.0);
                half4 spriteTint = unity_SpriteColor;
                spriteTint = (dot(spriteTint, half4(1.0, 1.0, 1.0, 1.0)) > 0.0) ? spriteTint : half4(1.0, 1.0, 1.0, 1.0);
                float3 positionOS = IN.positionOS.xyz;
                positionOS.xy *= flip;
                OUT.positionCS = TransformObjectToHClip(positionOS);
                OUT.uv = IN.uv;
                OUT.spriteUVRect = IN.spriteUVRect;
                OUT.color = IN.color * _Color * spriteTint;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uvMin = IN.spriteUVRect.xy;
                float2 uvSize = IN.spriteUVRect.zw - uvMin;
                bool hasSpriteRect = all(uvSize > 0.0);
                if (!hasSpriteRect)
                {
                    uvMin = 0.0;
                    uvSize = 1.0;
                }

                float2 spriteSize = uvSize * _MainTex_TexelSize.zw;
                float aspect = all(spriteSize > 0.0) ? spriteSize.x / spriteSize.y : 1.0;
                float2 localUV = (IN.uv - uvMin) / uvSize;
                float2 source = TRANSFORM_TEX(localUV, _MainTex);

                float progress = saturate(_Progress);
                if (progress > 0.0)
                {
                    float2 center = _Center.xy;
                    float2 aspectScale = float2(aspect, 1.0);
                    float2 delta = (source - center) * aspectScale;
                    float2 farthestCorner = max(abs(center), abs(1.0 - center)) * aspectScale;
                    float minimumPullScale = max(1.0 - progress * saturate(_Pull), 0.001);
                    float radiusFraction = saturate(length(delta) / (length(farthestCorner) * minimumPullScale));
                    float delay = 0.55 * (1.0 - radiusFraction);
                    float engagement = smoothstep(delay, delay + 0.25, progress);
                    float outerWeight = pow(radiusFraction, max(_SwirlPower, 0.001));
                    float angle = -_SwirlTurns * 6.283185307179586 * progress * engagement * lerp(0.25, 1.0, outerWeight);
                    float sine, cosine;
                    sincos(angle, sine, cosine);
                    float2 rotated = float2(cosine * delta.x - sine * delta.y, sine * delta.x + cosine * delta.y);
                    float pullScale = lerp(1.0, minimumPullScale, engagement);
                    source = center + rotated / (pullScale * aspectScale);
                }

                if (any(source < -0.000001) || any(source > 1.000001))
                    return half4(0.0, 0.0, 0.0, 0.0);

                float2 atlasUV = uvMin + source * uvSize;
                half4 color;
                if (hasSpriteRect)
                {
                    float2 inset = min(0.5 * abs(_MainTex_TexelSize.xy), 0.5 * uvSize);
                    atlasUV = clamp(atlasUV, uvMin + inset, uvMin + uvSize - inset);
                    color = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, atlasUV, 0);
                }
                else
                {
                    color = SAMPLE_TEXTURE2D(_MainTex, sampler_PointClamp, atlasUV);
                }
                color.rgb *= IN.color.rgb;
                color.a *= IN.color.a;
                return color;
            }
            ENDHLSL
        }
    }
}
