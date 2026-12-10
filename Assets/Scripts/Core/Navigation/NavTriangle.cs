using Unity.Mathematics;

internal struct NavTriangle
{
    public int3 vertices;
    public int3 neighbors;
    public ushort layerId;
    public float2 centroid;
}

internal struct NavChunkMeta
{
    public int triSlotStart;
    public int triCount;
}

internal struct NavSegment
{
    public float2 a;
    public float2 b;
}

internal static class NavGeometry
{
    public const float Epsilon = 0.0001f;

    public static double Cross(float2 a, float2 b, float2 c) =>
        ((double)b.x - a.x) * ((double)c.y - a.y) - ((double)b.y - a.y) * ((double)c.x - a.x);

    public static float2 Project(float2 point, float2 a, float2 b, float margin = 0f)
    {
        float2 edge = b - a;
        float lengthSq = math.lengthsq(edge);
        if (lengthSq <= 1e-12f)
            return a;
        float inset = math.min(0.5f, margin * math.rsqrt(lengthSq));
        return a + edge * math.clamp(math.dot(point - a, edge) / lengthSq, inset, 1f - inset);
    }

    public static bool OnSegment(float2 point, NavSegment segment) =>
        math.distancesq(point, Project(point, segment.a, segment.b)) <= Epsilon * Epsilon;

    public static bool Contains(float2 point, float2 a, float2 b, float2 c) =>
        Cross(a, b, point) >= -Epsilon && Cross(b, c, point) >= -Epsilon && Cross(c, a, point) >= -Epsilon;

    public static float MinimumAngleCos(float2 a, float2 b, float2 c)
    {
        float2 ab = math.normalizesafe(b - a);
        float2 ac = math.normalizesafe(c - a);
        float2 bc = math.normalizesafe(c - b);
        return math.max(math.dot(ab, ac), math.max(math.dot(-ab, bc), math.dot(ac, bc)));
    }

    public static bool TryCircumcenter(float2 a, float2 b, float2 c, out float2 center)
    {
        float2 u = b - a;
        float2 v = c - a;
        float determinant = 2f * (u.x * v.y - u.y * v.x);
        center = a;
        if (math.abs(determinant) < 0.000001f)
            return false;

        float uSq = math.lengthsq(u);
        float vSq = math.lengthsq(v);
        center += new float2(v.y * uSq - u.y * vSq, u.x * vSq - v.x * uSq) / determinant;
        return true;
    }

    public static float2 LongestEdgeMidpoint(float2 a, float2 b, float2 c)
    {
        float ab = math.distancesq(a, b);
        float bc = math.distancesq(b, c);
        float ca = math.distancesq(c, a);
        if (ab >= bc && ab >= ca)
            return (a + b) * 0.5f;
        return bc >= ca ? (b + c) * 0.5f : (c + a) * 0.5f;
    }

    public static float2 Snap(float2 point) => math.round(point * 10000f) * 0.0001f;
}
