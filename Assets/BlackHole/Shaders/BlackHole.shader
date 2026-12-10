Shader "Hidden/Enforcement/Black Hole"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Front
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "BlackHole"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BlackHoleSource);

            float4 _BHCenter;
            float4 _BHAxis;
            float4 _BHDisc;
            float4 _BHMotion;
            float4 _BHColor;
            float4 _BHColor2;
            float4 _BHPhase;
            float4 _BHBurst;

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float PeriodicNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                float y0 = fmod(i.y, period);
                float y1 = fmod(i.y + 1, period);
                float a = Hash(float2(i.x, y0));
                float b = Hash(float2(i.x + 1, y0));
                float c = Hash(float2(i.x, y1));
                float d = Hash(float2(i.x + 1, y1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 ProjectToScreen(float3 positionWS, out bool valid)
            {
                float4 clip = mul(UNITY_MATRIX_VP, float4(positionWS, 1));
                valid = clip.w > 1e-4;
                float2 ndc = clip.xy / max(clip.w, 1e-4);
                return float2(ndc.x * 0.5 + 0.5, ndc.y * 0.5 * _ProjectionParams.x + 0.5);
            }

            float3 DiscGradient(float u)
            {
                float3 hot = float3(5.0, 3.6, 2.4);
                float3 inner = lerp(hot, _BHColor.rgb, smoothstep(0.0, 0.35, u));
                return lerp(inner, _BHColor2.rgb, smoothstep(0.3, 0.95, u));
            }

            float4 SampleDisc(float3 hit, float3 viewDir, float3 center, float3 axis, float3 tangent,
                float3 bitangent, float inner, float outer)
            {
                float3 planar = hit - center;
                planar -= axis * dot(planar, axis);
                float rr = length(planar);
                if (rr <= inner || rr >= outer)
                    return 0;

                float u = rr / outer;
                float angle = atan2(dot(planar, bitangent), dot(planar, tangent)) / TWO_PI + 0.5;
                float clock = _Time.y * _BHPhase.y + _BHPhase.x;
                float spin = frac(clock * _BHMotion.x * 0.012);
                float flow = clock * _BHDisc.w;
                float lu = log(max(u, 0.05));
                float across = angle * 6.0 - lu * 2.6 + spin * 6.0;
                float along = lu * 2.2 + flow * 0.5;
                float n0 = PeriodicNoise(float2(along, across), 6.0);
                float n1 = PeriodicNoise(float2(along * 2.4 + 3.1 + flow * 0.6, across * 2.0), 12.0);
                float streak = saturate(n0 * 0.65 + n1 * 0.55 - 0.15);
                streak = streak * streak * (3 - 2 * streak);

                float edgeIn = smoothstep(inner, inner + 0.22 * (outer - inner), rr);
                float edgeOut = 1 - smoothstep(0.45, 1.0, u);
                float fade = edgeIn * edgeOut;

                float3 velocity = normalize(cross(axis, planar) + 1e-5);
                float beaming = 1 + clamp(dot(velocity, -viewDir), -1, 1) * 0.6 * (_BHMotion.y / 30.0);

                float wave = 0.5 + 0.5 * sin(TWO_PI * (across * 0.5 + along * 0.35));
                float pulse = lerp(1.0, 0.25 + 1.5 * wave * wave, saturate(u * 2.0));
                float brightness = (0.35 + 1.5 * streak) * pulse * beaming * lerp(2.0, 0.6, saturate(u * 1.3));
                float alpha = saturate(0.4 + 0.8 * streak) * fade * _BHColor.a;
                return float4(DiscGradient(u) * brightness * alpha, alpha);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                float3 center = _BHCenter.xyz;
                float sphereRadius = _BHCenter.w;
                float radius = _BHBurst.y > 0 ? _BHBurst.y : sphereRadius;
                float3 axis = _BHAxis.xyz;
                float horizon = _BHAxis.w * radius;
                float inner = max(_BHDisc.x * radius, horizon * 1.05);
                float outer = _BHDisc.y * radius;
                float gravity = _BHDisc.z;

                float3 origin = _WorldSpaceCameraPos;
                float3 dir = normalize(input.positionWS - origin);
                if (unity_OrthoParams.w > 0.5)
                {
                    dir = normalize(-UNITY_MATRIX_V[2].xyz);
                    origin = input.positionWS - dir * 4 * radius;
                }

                float tClosest = dot(center - origin, dir);
                float3 closestPoint = origin + dir * tClosest;
                float3 offset = closestPoint - center;
                float b = length(offset);
                if (b >= sphereRadius)
                    discard;

                float rawDepth = SampleSceneDepth(screenUV);
                float3 scenePos = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float tScene = dot(scenePos - origin, dir);
                #if UNITY_REVERSED_Z
                    tScene = rawDepth <= 1e-6 ? 1e8 : tScene;
                #else
                    tScene = rawDepth >= 0.9999 ? 1e8 : tScene;
                #endif
                float tEntry = tClosest - sqrt(max(sphereRadius * sphereRadius - b * b, 0));
                if (tScene < max(tEntry, 0))
                    discard;
                bool lensed = tScene > tClosest;

                float burstT = _BHBurst.x;
                float burstMode = _BHBurst.z;
                float live = burstMode > 0 ? 1 - smoothstep(0.0, 0.3, burstT) : 1;

                float3 tangent = normalize(cross(axis, abs(axis.x) < 0.99 ? float3(1, 0, 0) : float3(0, 1, 0)));
                float3 bitangent = cross(axis, tangent);

                float4 front = 0;
                float denominator = dot(dir, axis);
                if (abs(denominator) > 1e-5)
                {
                    float t1 = dot(center - origin, axis) / denominator;
                    if (t1 > 0 && t1 < min(tClosest, tScene))
                        front = SampleDisc(origin + dir * t1, dir, center, axis, tangent, bitangent, inner, outer);
                }

                front *= live;

                float lensWeight = saturate((tScene - tClosest) / max(radius * 0.08, 1e-3));
                float3 outward = b > 1e-4 ? offset / b : cross(dir, axis);
                float bend = lensWeight > 0 ? clamp(gravity * 8.0 * horizon / max(b, horizon), 0, 1.4) : 0;
                float3 bentDir = normalize(dir - outward * bend);

                float4 back = 0;
                if (lensed && b > horizon)
                {
                    float bentDenominator = dot(bentDir, axis);
                    if (abs(bentDenominator) > 1e-5)
                    {
                        float t2 = dot(center - closestPoint, axis) / bentDenominator;
                        if (t2 > 0 && tClosest + t2 < tScene)
                            back = SampleDisc(closestPoint + bentDir * t2, bentDir, center, axis, tangent,
                                bitangent, inner, outer);
                    }
                }

                back *= live;

                float2 sampleUV = screenUV;
                if (lensWeight > 0)
                {
                    bool valid;
                    float2 projected = ProjectToScreen(closestPoint + bentDir * (radius * 64), valid);
                    if (valid)
                    {
                        float rim = (1 - smoothstep(0.55, 1.0, b / radius)) * lensWeight;
                        float2 edge = abs(projected * 2 - 1);
                        float screenFade = 1 - smoothstep(0.85, 1.0, max(edge.x, edge.y));
                        sampleUV = lerp(screenUV, projected, rim * screenFade);

                        bool centerValid;
                        float2 centerUV = ProjectToScreen(center, centerValid);
                        if (centerValid)
                        {
                            float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                            float twist = _BHDisc.w * 0.9 * pow(saturate(1 - b / radius), 2) * screenFade * lensWeight;
                            float2 delta = sampleUV - centerUV;
                            delta.x *= aspect;
                            float s, c;
                            sincos(twist, s, c);
                            delta = float2(delta.x * c - delta.y * s, delta.x * s + delta.y * c);
                            delta.x /= aspect;
                            sampleUV = centerUV + delta;
                        }
                    }
                }

                if (lensWeight > 0)
                {
                    float2 clampedUV = clamp(sampleUV, 0.0005, 0.9995);
                    float sampledDepth = SampleSceneDepth(clampedUV);
                    float3 sampledPos = ComputeWorldSpacePosition(clampedUV, sampledDepth, UNITY_MATRIX_I_VP);
                    float3 viewForward = -UNITY_MATRIX_V[2].xyz;
                    float sampledEye = dot(sampledPos - _WorldSpaceCameraPos, viewForward);
                    float centerEye = dot(center - _WorldSpaceCameraPos, viewForward);
                    float currentEye = dot(scenePos - _WorldSpaceCameraPos, viewForward);
                    float nearer = tScene > 1e7 ? centerEye - sampledEye - 0.25 * radius
                        : currentEye - sampledEye - 0.8 * radius;
                    float sampledWeight = 1 - saturate(nearer / (0.5 * radius));
                    sampleUV = lerp(screenUV, sampleUV, sampledWeight);
                }

                float3 burstAdd = 0;
                if (burstMode != 0)
                {
                    float ringRadius = burstMode > 0 ? sphereRadius * (1 - pow(1 - burstT, 2.5))
                        : sphereRadius * (1 - burstT * burstT);
                    float ringWidth = max(sphereRadius * 0.05, radius * 0.25) * (burstMode > 0 ? 1.0 : 0.6);
                    float band = exp(-pow((b - ringRadius) / ringWidth, 2));
                    float strength = burstMode > 0 ? pow(1 - burstT, 1.5)
                        : smoothstep(0.0, 0.15, burstT) * (1 - smoothstep(0.7, 1.0, burstT));
                    bool burstValid;
                    float2 burstCenter = ProjectToScreen(center, burstValid);
                    if (burstValid)
                    {
                        float2 radial = screenUV - burstCenter;
                        float2 radialDir = radial / max(length(radial), 1e-4);
                        sampleUV += radialDir * band * strength * 0.03 * (burstMode > 0 ? 1.0 : -1.0);
                    }
                    float flash = burstMode > 0 ? exp(-b / (radius * 2.5)) * pow(saturate(1 - burstT / 0.3), 2) : 0;
                    float3 burstColor = lerp(_BHColor.rgb, float3(4.0, 3.0, 2.4), 0.55);
                    burstAdd = burstColor * band * strength * 1.4 + float3(4.0, 3.2, 2.6) * flash;
                }

                float3 background = SAMPLE_TEXTURE2D_LOD(_BlackHoleSource, sampler_LinearClamp,
                    clamp(sampleUV, 0.0005, 0.9995), 0).rgb;

                float shadow = (lensed ? 1 - smoothstep(horizon * 0.96, horizon, b) : 0) * live * lensWeight;
                float ringDistance = max(b - horizon, 0) / horizon;
                float glow = lensed ? exp(-ringDistance / 0.4) * (1 - shadow) * live * lensWeight : 0;
                float halo = lensed ? exp(-ringDistance / 1.4) * (1 - shadow) * 0.22 * live * lensWeight : 0;
                float3 ringColor = float3(4.0, 3.0, 2.2) * glow + _BHColor.rgb * halo;

                float3 result = front.rgb;
                float transmittance = 1 - front.a;
                result += transmittance * back.rgb;
                transmittance *= 1 - back.a;
                result += transmittance * ringColor;
                result += transmittance * background * (1 - shadow) * (1 - saturate(glow * 0.6));
                result += burstAdd;
                return float4(result, 1);
            }
            ENDHLSL
        }
    }
}
