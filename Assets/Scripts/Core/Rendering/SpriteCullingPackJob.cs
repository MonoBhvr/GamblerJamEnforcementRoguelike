using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

internal struct SpriteShadowVolume
{
    public float4 farPlane;
    public float3 direction;
    public float maxDistance;
    public float minReceiverY;
}

[BurstCompile]
internal struct CullAndPackSpritesJob : IJob
{
    [ReadOnly] public NativeArray<float3> positions;
    [ReadOnly] public NativeArray<float2> facingDirs;
    [ReadOnly] public NativeArray<float> scales;
    [ReadOnly] public NativeArray<float> stateStartTimes;
    [ReadOnly] public NativeArray<float> animSpeeds;
    [ReadOnly] public NativeArray<ushort> clipIndices;
    [ReadOnly] public NativeArray<byte> flags;
    [ReadOnly] public NativeArray<float4> planes;
    [WriteOnly] public NativeArray<SpriteInstanceData> instances;
    public NativeReference<int2> counts;
    public NativeReference<float3> boundsMin;
    public NativeReference<float3> boundsMax;
    public SpriteShadowVolume shadow;
    public float3 billboardUp;
    public int clipCount;

    public void Execute()
    {
        int count = 0;
        int visibleCount = 0;
        float3 min = new(float.PositiveInfinity);
        float3 max = new(float.NegativeInfinity);
        for (int i = 0; i < positions.Length; i++)
        {
            if ((flags[i] & (byte)EnemyFlags.Visible) == 0 || scales[i] <= 0f || clipIndices[i] >= clipCount ||
                !IntersectsFrustum(positions[i], scales[i], billboardUp, planes, shadow, out bool visible))
                continue;

            visibleCount += math.select(0, 1, visible);
            instances[count++] = new SpriteInstanceData
            {
                worldPos = positions[i],
                scale = scales[i],
                facingDir = facingDirs[i],
                stateStartTime = stateStartTimes[i],
                packedMeta = SpriteInstanceData.Pack(clipIndices[i], animSpeeds[i], (byte)(flags[i] >> 1))
            };
            GrowBounds(positions[i], scales[i], billboardUp, ref min, ref max);
        }
        counts.Value = new int2(count, visibleCount);
        boundsMin.Value = min;
        boundsMax.Value = max;
    }

    public static bool IntersectsFrustum(float3 position, float scale, float3 up, NativeArray<float4> planes,
        in SpriteShadowVolume shadow, out bool visible)
    {
        float3 center = position + up * (0.5f * scale);
        float radius = 0.707107f * scale;
        int firstOutsidePlane = 0;
        while (firstOutsidePlane < planes.Length)
        {
            float4 plane = planes[firstOutsidePlane];
            if (math.dot(plane.xyz, center) + plane.w < -radius)
                break;
            firstOutsidePlane++;
        }

        visible = firstOutsidePlane == planes.Length;
        if (visible)
            return true;

        float tMin = 0f;
        float tMax = shadow.maxDistance;
        if (tMax <= 0f)
            return false;
        if (shadow.direction.y < -1e-4f && math.isfinite(shadow.minReceiverY))
            tMax = math.min(tMax, (center.y + radius - shadow.minReceiverY) / -shadow.direction.y);
        if (tMax <= 0f)
            return false;

        if (!ClipShadowRay(planes[firstOutsidePlane], center, radius, shadow.direction, ref tMin, ref tMax) ||
            !ClipShadowRay(shadow.farPlane, center, radius, shadow.direction, ref tMin, ref tMax))
            return false;

        for (int i = 0; i < planes.Length; i++)
        {
            if (i != firstOutsidePlane &&
                !ClipShadowRay(planes[i], center, radius, shadow.direction, ref tMin, ref tMax))
                return false;
        }
        return true;
    }

    private static bool ClipShadowRay(float4 plane, float3 center, float radius, float3 direction,
        ref float tMin, ref float tMax)
    {
        float distance = math.dot(plane.xyz, center) + plane.w + radius;
        float approach = math.dot(plane.xyz, direction);
        if (distance < 0f)
        {
            if (approach <= 1e-6f)
                return false;
            tMin = math.max(tMin, -distance / approach);
        }
        else if (approach < -1e-6f)
            tMax = math.min(tMax, -distance / approach);
        return tMin <= tMax;
    }

    public static void GrowBounds(float3 position, float scale, float3 up, ref float3 min, ref float3 max)
    {
        float3 center = position + up * (0.5f * scale);
        float radius = 0.707107f * scale;
        min = math.min(min, center - radius);
        max = math.max(max, center + radius);
    }
}
