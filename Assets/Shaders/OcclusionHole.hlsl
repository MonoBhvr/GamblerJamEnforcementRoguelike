#ifndef ENFORCEMENT_OCCLUSION_HOLE_INCLUDED
#define ENFORCEMENT_OCCLUSION_HOLE_INCLUDED

float4 _OcclusionHolePos;
float4 _OcclusionHoleParams;

void OcclusionHoleClip(float3 positionWS, float2 screenPos)
{
    float radius = _OcclusionHolePos.w;
    if (radius <= 0.0)
        return;
    float3 camPos = _WorldSpaceCameraPos;
    float3 toPlayer = _OcclusionHolePos.xyz - camPos;
    float dist = length(toPlayer);
    float3 dir = toPlayer / max(dist, 0.0001);
    float3 toFrag = positionWS - camPos;
    float t = dot(toFrag, dir);
    if (t <= 0.0 || t >= dist - _OcclusionHoleParams.x)
        return;
    if (positionWS.y < _OcclusionHoleParams.y)
        return;
    float3 offset = toFrag - dir * t;
    float3 right = UNITY_MATRIX_V[0].xyz;
    float sideways = dot(offset, right);
    float vertical = length(offset - right * sideways);
    float perp = length(float2(sideways * _OcclusionHoleParams.z, vertical));
    float edge = smoothstep(radius, radius * 0.6, perp);
    float noise = frac(52.9829189 * frac(dot(screenPos, float2(0.06711056, 0.00583715))));
    clip(edge > noise ? -1.0 : 1.0);
}

#endif
