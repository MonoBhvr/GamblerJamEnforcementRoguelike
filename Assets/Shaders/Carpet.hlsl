#ifndef NATURE_CARPET_INCLUDED
#define NATURE_CARPET_INCLUDED

#include "Assets/Shaders/NatureZoneGrass.hlsl"

float4 _CarpetData[4];
float4 _CarpetField[4];
float4 _CarpetBorder[4];
float4 _CarpetAccent[4];
float4 _CarpetLine[4];
float4 _CarpetShape[4];
float4 _CarpetSoft[4];
float _CarpetCount;

float CarpetLine(float r, float center, float halfWidth, float soft)
{
    return (1.0 - smoothstep(0.0, halfWidth + soft, abs(r - center))) * 0.45;
}

float CarpetMask(float value, float edge, float soft)
{
    return smoothstep(edge - soft, edge + soft, value);
}

half3 CarpetPattern(int index, float2 local, float radius, out float coverage)
{
    float motifCount = _CarpetShape[index].x;
    float fringeCount = _CarpetShape[index].y;
    float fringeSize = _CarpetShape[index].z;
    float weaveStrength = _CarpetShape[index].w;
    float wobble = _CarpetSoft[index].x;
    float soft = _CarpetSoft[index].y;
    float fade = _CarpetSoft[index].z;

    half3 fieldColor = _CarpetField[index].rgb;
    half3 borderColor = _CarpetBorder[index].rgb;
    half3 accentColor = _CarpetAccent[index].rgb;
    half3 lineColor = _CarpetLine[index].rgb;

    float2 warp = float2(NatureZoneNoise(local * 0.9), NatureZoneNoise(local * 0.9 + 5.3)) - 0.5;
    float2 q = (local + warp * wobble * radius * 2.0) / max(radius, 0.0001);
    float r = length(q);
    float ang = atan2(q.y, q.x) * 0.15915494 + 0.5;
    float theta = ang * 6.2831853;

    float fringeStart = 1.0 - fringeSize;
    float jitter = NatureZoneNoise(float2(floor(ang * fringeCount), 3.1));
    float tooth = abs(frac(ang * fringeCount) - 0.5) * 2.0;
    float fringeCut = (r > fringeStart) ? (0.75 - tooth - jitter * 0.35 - (r - fringeStart) * 2.0) : 1.0;
    coverage = smoothstep(-0.01, 0.01, min(1.0 - r, fringeCut));

    half3 color = fieldColor;

    float starEdge = 0.2 + 0.05 * cos(theta * 8.0);
    float medallion = 1.0 - CarpetMask(r, starEdge, soft);
    color = lerp(color, borderColor, medallion * 0.8);
    float core = 1.0 - smoothstep(0.03, 0.08, r);
    color = lerp(color, accentColor, core * 0.6);
    color = lerp(color, lineColor, CarpetLine(r, starEdge, 0.014, soft));

    float t = (r - 0.42) / 0.28;
    float m = 1.0 - abs(frac(ang * motifCount) - 0.5) * 2.0;
    float band = CarpetMask(t, 0.0, soft) * (1.0 - CarpetMask(t, 1.0, soft));
    float teeth = band * (1.0 - CarpetMask(t - m, 0.0, soft));
    color = lerp(color, accentColor, teeth * 0.55);

    float borderStart = 0.78;
    float borderEnd = fringeStart - 0.012;
    float inBorder = CarpetMask(r, borderStart, soft) * (1.0 - CarpetMask(r, borderEnd, soft));
    color = lerp(color, borderColor, inBorder * 0.85);

    float borderMid = (borderStart + borderEnd) * 0.5;
    float n = motifCount * 2.0;
    float x = (frac(ang * n) - 0.5) * (6.2831853 * borderMid / n);
    float diamond = (1.0 - CarpetMask(abs(x) + abs(r - borderMid), 0.04, soft)) * inBorder;
    color = lerp(color, accentColor, diamond * 0.5);

    color = lerp(color, lineColor, CarpetLine(r, borderStart, 0.012, soft));
    color = lerp(color, lineColor, CarpetLine(r, borderEnd, 0.012, soft));
    color = lerp(color, lineColor, CarpetLine(r, 0.72, 0.008, soft) * 0.7);

    if (r > fringeStart)
        color = lerp(accentColor, accentColor * 0.75, tooth * 0.6 + jitter * 0.3);

    float luma = dot(color, half3(0.299, 0.587, 0.114));
    color = lerp(color, half3(luma, luma, luma) * 0.9 + accentColor * 0.12, fade);

    float2 w = local * 140.0;
    float weave = sin(w.x) * sin(w.y);
    float mottle = NatureZoneNoise(local * 4.0) - 0.5;
    color *= 1.0 + weave * weaveStrength + mottle * 0.3;
    return color;
}

half3 CarpetApply(float3 positionWS, float3 normalWS, half3 baseAlbedo)
{
    if (_CarpetCount < 0.5)
        return baseAlbedo;

    float facing = smoothstep(-0.35, -0.1, normalize(normalWS).y);
    if (facing <= 0.0)
        return baseAlbedo;

    int count = min((int)_CarpetCount, 4);
    [loop] for (int i = 0; i < count; i++)
    {
        float4 data = _CarpetData[i];
        if (data.w <= 0.001)
            continue;

        float2 local = positionWS.xz - data.xz;
        float radius = data.w;
        float reach = radius * (1.0 + _CarpetSoft[i].x * 3.0);
        if (dot(local, local) > reach * reach)
            continue;

        float range = _CarpetSoft[i].w;
        float below = data.y - positionWS.y;
        float height = (1.0 - smoothstep(range, range + 0.75, below)) * (1.0 - smoothstep(0.05, 0.15, -below));
        if (height <= 0.0)
            continue;

        float coverage;
        half3 color = CarpetPattern(i, local, radius, coverage);
        baseAlbedo = lerp(baseAlbedo, color, coverage * height * facing);
    }
    return baseAlbedo;
}

#endif
