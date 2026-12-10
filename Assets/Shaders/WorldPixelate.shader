Shader "Hidden/Enforcement/World Pixelate"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Stencil { Ref 8 ReadMask 8 Comp NotEqual Pass Keep }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _WorldPixelateParams;
        float4 _WorldPixelateOffset;

        float4 Fetch(int2 pixel)
        {
            return LOAD_TEXTURE2D_X(_BlitTexture, pixel);
        }
        ENDHLSL

        Pass
        {
            Name "Capture"
            Blend Off
            ColorMask RGBA

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Capture

            float4 Capture(Varyings input) : SV_Target
            {
                return float4(Fetch((int2)input.positionCS.xy).rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Resolve"
            Blend Off
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Resolve

            float3 Compress(float3 c)
            {
                return c / (1.0 + c);
            }

            float Distance2(float3 a, float3 b)
            {
                float3 d = a - b;
                return dot(d, d);
            }

            float4 Resolve(Varyings input) : SV_Target
            {
                int2 pixel = (int2)input.positionCS.xy;
                int size = max((int)_WorldPixelateParams.x, 1);
                int mode = (int)_WorldPixelateParams.y;
                float bias = _WorldPixelateParams.z;
                int2 anchor = (int2)_WorldPixelateOffset.xy;
                int2 origin = ((pixel + anchor) / size) * size - anchor;

                if (mode == 0)
                {
                    float4 c = Fetch(origin + size / 2);
                    [branch] if (c.a > 0.0)
                        return float4(c.rgb, 1.0);
                    return float4(Fetch(pixel).rgb, 1.0);
                }

                float4 taps[16];
                float3 mean = 0;
                float weight = 0;
                [unroll] for (int i = 0; i < 16; i++)
                {
                    int2 offset = int2((size * (2 * (i & 3) + 1)) / 8, (size * (2 * (i >> 2) + 1)) / 8);
                    taps[i] = Fetch(origin + offset);
                    mean += Compress(taps[i].rgb) * taps[i].a;
                    weight += taps[i].a;
                }
                if (weight <= 0.0)
                    return float4(Fetch(pixel).rgb, 1.0);
                mean /= weight;

                int ia = 0;
                float far = -1.0;
                [unroll] for (int j = 0; j < 16; j++)
                {
                    float d = taps[j].a > 0.0 ? Distance2(Compress(taps[j].rgb), mean) : -1.0;
                    if (d > far)
                    {
                        far = d;
                        ia = j;
                    }
                }

                float3 colorA = Compress(taps[ia].rgb);
                int ib = ia;
                far = -1.0;
                [unroll] for (int k = 0; k < 16; k++)
                {
                    float d = taps[k].a > 0.0 ? Distance2(Compress(taps[k].rgb), colorA) : -1.0;
                    if (d > far)
                    {
                        far = d;
                        ib = k;
                    }
                }

                float3 colorB = Compress(taps[ib].rgb);
                float3 sumA = 0;
                float3 sumB = 0;
                float countA = 0;
                float countB = 0;
                [unroll] for (int m = 0; m < 16; m++)
                {
                    if (taps[m].a <= 0.0)
                        continue;
                    float3 c = Compress(taps[m].rgb);
                    if (Distance2(c, colorA) <= Distance2(c, colorB))
                    {
                        sumA += taps[m].rgb;
                        countA += 1.0;
                    }
                    else
                    {
                        sumB += taps[m].rgb;
                        countB += 1.0;
                    }
                }

                if (countB <= 0.0 || Distance2(colorA, colorB) < 0.004)
                    return float4((sumA + sumB) / (countA + countB), 1.0);

                float minorityFraction = min(countA, countB) / (countA + countB);
                bool pickA = countA >= countB;
                if (minorityFraction >= bias)
                    pickA = countA < countB;
                else if (countA == countB)
                    pickA = true;
                return float4(pickA ? sumA / countA : sumB / countB, 1.0);
            }
            ENDHLSL
        }
    }
}
