#ifndef NATURE_ZONE_GRASS_INCLUDED
#define NATURE_ZONE_GRASS_INCLUDED

float4 _NatureZoneData[4];
float _NatureZoneCount;
TEXTURE2D(_NatureZoneProfile);
SAMPLER(sampler_NatureZoneProfile);

float NatureZoneHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float NatureZoneNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = NatureZoneHash(i);
    float b = NatureZoneHash(i + float2(1, 0));
    float c = NatureZoneHash(i + float2(0, 1));
    float d = NatureZoneHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float NatureZoneFbm(float2 p)
{
    return NatureZoneNoise(p) * 0.5 + NatureZoneNoise(p * 2.03 + 17.1) * 0.3 + NatureZoneNoise(p * 4.1 + 3.7) * 0.2;
}

float NatureZoneMask(float3 positionWS, out float edgeBand)
{
    float mask = 0;
    edgeBand = 0;
    int count = min((int)_NatureZoneCount, 4);
    [loop] for (int i = 0; i < count; i++)
    {
        float4 zone = _NatureZoneData[i];
        if (zone.w <= 0.001)
            continue;
        float2 d = positionWS.xz - zone.xz;
        float dist = length(d);
        float u = atan2(d.y, d.x) * 0.15915494 + 0.5;
        float factor = SAMPLE_TEXTURE2D_LOD(_NatureZoneProfile, sampler_NatureZoneProfile,
            float2(u, (i + 0.5) * 0.25), 0).r;
        float edge = zone.w * factor;
        dist += (NatureZoneNoise(positionWS.xz * 5.0) - 0.5) * 0.3;
        float width = min(lerp(0.25, 0.7, saturate(zone.w / 8.0)), zone.w * 0.5);
        float m = 1.0 - smoothstep(edge - 0.02, edge, dist);
        float bandWidth = min(width * 0.2, 0.08);
        float band = (1.0 - smoothstep(edge - 0.02, edge, dist)) * smoothstep(edge - bandWidth - 0.02, edge - bandWidth, dist);
        mask = max(mask, m);
        edgeBand = max(edgeBand, band);
    }
    return mask;
}

half3 NatureZoneGrassPalette(float2 p, out float fine)
{
    float large = NatureZoneFbm(p * 0.35);
    float patch = NatureZoneFbm(p * 1.7 + 11.0);
    float streakA = NatureZoneNoise(float2(p.x * 24.0, p.y * 5.0));
    float streakB = NatureZoneNoise(float2(p.x * 6.0 + 9.0, p.y * 26.0));
    fine = lerp(streakA, streakB, NatureZoneNoise(p * 2.3));
    float speck = NatureZoneNoise(p * 55.0);

    half3 deepGreen = half3(0.06, 0.18, 0.05);
    half3 midGreen = half3(0.16, 0.36, 0.08);
    half3 lightGreen = half3(0.34, 0.54, 0.13);
    half3 dryGreen = half3(0.50, 0.49, 0.19);

    half3 grass = lerp(deepGreen, midGreen, smoothstep(0.25, 0.75, patch));
    grass = lerp(grass, lightGreen, smoothstep(0.45, 0.9, fine) * 0.65);
    grass = lerp(grass, dryGreen, smoothstep(0.55, 0.8, large) * 0.45);
    grass *= 0.72 + fine * 0.38 + (speck - 0.5) * 0.18;

    return grass;
}

half3 NatureZoneGrassColor(float3 positionWS, float3 normalWS, half3 baseAlbedo, float mask)
{
    float3 w = pow(abs(normalize(normalWS)), 4.0);
    w /= max(w.x + w.y + w.z, 0.0001);

    float fineTop;
    half3 grass = NatureZoneGrassPalette(positionWS.xz, fineTop) * w.y;
    float fine = fineTop * w.y;

    if (w.x > 0.02)
    {
        float fineX;
        grass += NatureZoneGrassPalette(positionWS.zy, fineX) * w.x;
        fine += fineX * w.x;
    }
    if (w.z > 0.02)
    {
        float fineZ;
        grass += NatureZoneGrassPalette(positionWS.xy, fineZ) * w.z;
        fine += fineZ * w.z;
    }

    float norm = w.y + (w.x > 0.02 ? w.x : 0.0) + (w.z > 0.02 ? w.z : 0.0);
    grass /= max(norm, 0.0001);
    fine /= max(norm, 0.0001);

    float cover = smoothstep(0.35, 0.55, mask * 1.25 - fine * 0.5);
    return lerp(baseAlbedo, grass, cover);
}

half3 NatureZoneApply(float3 positionWS, float3 normalWS, half3 baseAlbedo)
{
    if (_NatureZoneCount < 0.5)
        return baseAlbedo;
    float edgeBand;
    float mask = NatureZoneMask(positionWS, edgeBand);
    half3 color = NatureZoneGrassColor(positionWS, normalWS, baseAlbedo, mask);
    half3 rimColor = half3(0.86, 0.92, 0.62);
    return lerp(color, rimColor, edgeBand);
}

#endif
