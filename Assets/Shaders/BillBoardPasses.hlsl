#ifndef ENFORCEMENT_BILLBOARD_PASSES_INCLUDED
#define ENFORCEMENT_BILLBOARD_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    float4 _BaseMap_ST;
    float4 _Pivot;
    float _CameraPush;
    #if defined(BILLBOARD_FLAT)
        float _Tilt;
        float _AspectFix;
    #endif
CBUFFER_END

float3 _LightDirection;
float3 _LightPosition;

struct BillboardAttributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
};

struct BillboardVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 depthClip : TEXCOORD2;
    float3 positionWS : TEXCOORD3;
};

#if defined(BILLBOARD_FLAT)
float3 GetFlatBillboardRightWS()
{
    float3 axisX = unity_ObjectToWorld._m00_m10_m20;
    axisX.y = 0.0;
    return dot(axisX, axisX) > 1e-8 ? normalize(axisX) : float3(1, 0, 0);
}

float3 GetFlatBillboardPositionWS(float3 positionOS, out float3 facing, out float3 uprightWS)
{
    float3 pivotWS = TransformObjectToWorld(float3(_Pivot.xy, 0));
    float3 right = GetFlatBillboardRightWS();
    float3 viewDir = unity_OrthoParams.w > 0.5 ? GetViewForwardDir()
        : SafeNormalize(pivotWS - GetCameraPositionWS());

    float3 flatView = viewDir - right * dot(viewDir, right);
    float3 up = float3(0, 1, 0);
    facing = cross(right, up);
    if (dot(flatView, flatView) > 1e-6)
    {
        float3 tiltUp = cross(-flatView, right);
        tiltUp = tiltUp.y < 0.0 ? -tiltUp : tiltUp;
        up = normalize(lerp(up, normalize(tiltUp), saturate(_Tilt)));
        facing = normalize(-flatView);
    }

    float2 spriteXY = positionOS.xy;
    spriteXY.x *= unity_SpriteProps.x < 0.0 ? -1.0 : 1.0;
    spriteXY.y *= unity_SpriteProps.y < 0.0 ? -1.0 : 1.0;
    spriteXY -= _Pivot.xy;

    float projectedHeight = length(up - viewDir * dot(up, viewDir));
    spriteXY.y *= lerp(1.0, rcp(max(projectedHeight, 0.3)), saturate(_AspectFix));

    uprightWS = pivotWS + right * spriteXY.x + float3(0, 1, 0) * spriteXY.y;
    return pivotWS + right * spriteXY.x + up * spriteXY.y + facing * positionOS.z;
}
#endif

float3 GetBillboardPositionWS(float3 positionOS, out float3 forward, out float3 uprightWS)
{
    float3 pivotWS = TransformObjectToWorld(float3(_Pivot.xy, 0));
    #if defined(BILLBOARD_FLAT)
        return GetFlatBillboardPositionWS(positionOS, forward, uprightWS);
    #endif
    #if defined(BILLBOARD_ROTATED)
        float3 planeNormal = -GetViewForwardDir();
        float3 axisX = unity_ObjectToWorld._m00_m10_m20;
        float3 axisY = unity_ObjectToWorld._m01_m11_m21;
        float3 rightP = axisX - planeNormal * dot(axisX, planeNormal);
        float3 upP = axisY - planeNormal * dot(axisY, planeNormal);
        float3 rotRight = dot(rightP, rightP) > 1e-8 ? normalize(rightP)
            : (dot(upP, upP) > 1e-8 ? cross(normalize(upP), planeNormal) : cross(float3(0, 1, 0), planeNormal));
        rotRight = dot(rotRight, rotRight) > 1e-8 ? normalize(rotRight) : float3(1, 0, 0);
        float3 rotUp = cross(planeNormal, rotRight);
        forward = planeNormal;
        float3 spriteOS = positionOS;
        spriteOS.x *= unity_SpriteProps.x < 0.0 ? -1.0 : 1.0;
        spriteOS.y *= unity_SpriteProps.y < 0.0 ? -1.0 : 1.0;
        spriteOS.xy -= _Pivot.xy;
        uprightWS = pivotWS + rotRight * spriteOS.x + rotUp * spriteOS.y;
        return uprightWS + planeNormal * spriteOS.z;
    #endif

    float3 toCamera = GetCameraPositionWS() - pivotWS;
    #if defined(BILLBOARD_Y_AXIS)
        toCamera.y = 0.0;
    #endif

    forward = dot(toCamera, toCamera) > 1e-8 ? normalize(toCamera) : float3(0, 0, 1);
    float3 right = cross(float3(0, 1, 0), forward);
    right = dot(right, right) > 1e-8 ? normalize(right) : float3(1, 0, 0);
    float3 up = cross(forward, right);
    positionOS.x *= unity_SpriteProps.x < 0.0 ? -1.0 : 1.0;
    positionOS.y *= unity_SpriteProps.y < 0.0 ? -1.0 : 1.0;
    positionOS.xy -= _Pivot.xy;
    uprightWS = pivotWS + right * positionOS.x + float3(0, 1, 0) * positionOS.y;
    return pivotWS + right * positionOS.x + up * positionOS.y + forward * positionOS.z;
}

float2 GetBillboardDepthClip(float3 uprightWS, float3 pivotWS)
{
    float3 toCamera = unity_OrthoParams.w > 0.5 ? -GetViewForwardDir()
        : SafeNormalize(GetCameraPositionWS() - pivotWS);
    return TransformWorldToHClip(uprightWS + toCamera * _CameraPush).zw;
}

float GetBillboardDepth(float2 depthClip)
{
    float depth = depthClip.x / max(depthClip.y, 1e-5);
    #if !UNITY_REVERSED_Z
        depth = (depth - UNITY_NEAR_CLIP_VALUE) / (1.0 - UNITY_NEAR_CLIP_VALUE);
    #endif
    return saturate(depth);
}

half4 SampleBillboard(float2 uv)
{
    half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap)) * _BaseColor;
    color *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
    clip(color.a - 0.001h);
    return color;
}

BillboardVaryings BillboardVertex(BillboardAttributes input)
{
    BillboardVaryings output;
    float3 forward, uprightWS;
    float3 positionWS = GetBillboardPositionWS(input.positionOS.xyz, forward, uprightWS);
    output.positionCS = TransformWorldToHClip(positionWS);
    output.uv = input.uv;
    output.normalWS = forward;
    output.positionWS = positionWS;
    output.depthClip = GetBillboardDepthClip(uprightWS, TransformObjectToWorld(float3(_Pivot.xy, 0)));
    return output;
}

half4 BillboardFragment(BillboardVaryings input, out float depth : SV_Depth) : SV_Target
{
    depth = GetBillboardDepth(input.depthClip);
    return SampleBillboard(input.uv);
}

float BillboardDepthFragment(BillboardVaryings input, out float depth : SV_Depth) : SV_Target
{
    SampleBillboard(input.uv);
    depth = GetBillboardDepth(input.depthClip);
    return depth;
}

half4 BillboardShadowFragment(BillboardVaryings input) : SV_Target
{
    SampleBillboard(input.uv);
    return 0;
}

void BillboardDepthNormalsFragment(BillboardVaryings input, out half4 normal : SV_Target0
    #if defined(_WRITE_RENDERING_LAYERS)
        , out uint renderingLayers : SV_Target1
    #endif
    , out float depth : SV_Depth
)
{
    SampleBillboard(input.uv);
    depth = GetBillboardDepth(input.depthClip);
    float3 normalWS = normalize(input.normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 octNormal = PackNormalOctQuadEncode(normalWS);
        normal = half4(PackFloat2To888(saturate(octNormal * 0.5 + 0.5)), 0);
    #else
        normal = half4(normalWS, 0);
    #endif
    #if defined(_WRITE_RENDERING_LAYERS)
        renderingLayers = EncodeMeshRenderingLayer();
    #endif
}

float3 GetBillboardShadowPositionWS(float3 positionOS, out float3 normalWS)
{
    float3 pivotWS = TransformObjectToWorld(float3(_Pivot.xy, 0));
    #if defined(BILLBOARD_FLAT)
        float3 flatFacing, flatUprightWS;
        float3 flatPositionWS = GetFlatBillboardPositionWS(positionOS, flatFacing, flatUprightWS);
        normalWS = cross(GetFlatBillboardRightWS(), float3(0, 1, 0));
        return flatUprightWS;
    #endif
    float2 spriteXY = positionOS.xy;
    spriteXY.x *= unity_SpriteProps.x < 0.0 ? -1.0 : 1.0;
    spriteXY.y *= unity_SpriteProps.y < 0.0 ? -1.0 : 1.0;
    spriteXY -= _Pivot.xy;

    float3 worldUp = float3(0, 1, 0);
    #if defined(BILLBOARD_ROTATED)
        float3 planeNormal = -GetViewForwardDir();
        float3 camRight = cross(worldUp, planeNormal);
        camRight = dot(camRight, camRight) > 1e-8 ? normalize(camRight) : float3(1, 0, 0);
        float3 camUp = cross(planeNormal, camRight);
        float3 axisX = unity_ObjectToWorld._m00_m10_m20;
        float3 axisY = unity_ObjectToWorld._m01_m11_m21;
        float2 rot = float2(dot(axisX, camRight), dot(axisX, camUp));
        float2 rotY = float2(dot(axisY, camRight), dot(axisY, camUp));
        rot = dot(rot, rot) > 1e-8 ? normalize(rot)
            : (dot(rotY, rotY) > 1e-8 ? normalize(float2(rotY.y, -rotY.x)) : float2(1, 0));
        spriteXY = float2(rot.x * spriteXY.x - rot.y * spriteXY.y, rot.y * spriteXY.x + rot.x * spriteXY.y);
    #else
        float3 toCamera = GetCameraPositionWS() - pivotWS;
        float3 camRight = cross(worldUp, toCamera);
        camRight = dot(camRight, camRight) > 1e-8 ? normalize(camRight) : float3(1, 0, 0);
    #endif
    normalWS = normalize(cross(camRight, worldUp));
    return pivotWS + camRight * spriteXY.x + worldUp * spriteXY.y;
}

BillboardVaryings BillboardShadowVertex(BillboardAttributes input)
{
    BillboardVaryings output;
    float3 normalWS;
    float3 positionWS = GetBillboardShadowPositionWS(input.positionOS.xyz, normalWS);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 lightDirectionWS = SafeNormalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    if (dot(normalWS, lightDirectionWS) < 0.0)
        normalWS = -normalWS;

    positionWS = ApplyShadowBias(positionWS, normalWS, lightDirectionWS);
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(positionWS));
    output.uv = input.uv;
    output.normalWS = normalWS;
    output.depthClip = 0;
    return output;
}

#endif
