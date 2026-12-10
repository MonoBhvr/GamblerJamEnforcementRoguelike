using Unity.Collections;
using Unity.Mathematics;

internal static class MeshWalker
{
    public static int Walk(ref float2 position, float2 displacement, int index, float radius,
        NativeArray<NavTriangle> triangles, NativeArray<float2> vertices, in NavGridLookup lookup) =>
        Walk(ref position, displacement, index, radius, triangles, vertices, lookup, out _);

    public static int Walk(ref float2 position, float2 displacement, int index, float radius,
        NativeArray<NavTriangle> triangles, NativeArray<float2> vertices, in NavGridLookup lookup,
        out int transitionTriangle, NativeArray<int> flowNeighbors = default)
    {
        transitionTriangle = -1;
        if (math.lengthsq(displacement) < 1e-12f)
            return index;

        for (int step = 0; step < 8; step++)
        {
            var triangle = triangles[index];
            float fraction = 1f;
            int hit = -1;
            float2 normal = default;
            for (int edge = 0; edge < 3; edge++)
            {
                float2 a = vertices[triangle.vertices[edge]];
                float2 b = vertices[triangle.vertices[(edge + 1) % 3]];
                float2 segment = b - a;
                float2 inward = math.normalizesafe(new float2(-segment.y, segment.x));
                float approach = math.dot(displacement, inward);
                if (approach >= -1e-7f)
                    continue;
                float start = math.dot(position - a, inward);
                float inset = GetNeighbor(triangle, edge, index, triangles, flowNeighbors) < 0
                    ? math.min(radius, math.dot(triangle.centroid - a, inward)) : 0f;
                if (start + approach >= inset)
                    continue;
                float contact = math.max(0f, (start - inset) / -approach);
                if (contact >= fraction)
                    continue;
                hit = edge;
                fraction = contact;
                normal = inward;
            }

            position += displacement * fraction;
            if (hit < 0)
                return index;
            displacement *= 1f - fraction;

            int next = GetNeighbor(triangle, hit, index, triangles, flowNeighbors);
            if (next >= 0)
            {
                if (triangles[next].layerId != triangle.layerId)
                {
                    transitionTriangle = next;
                    return index;
                }
                index = next;
                continue;
            }

            displacement -= normal * math.dot(displacement, normal);
            if (math.lengthsq(displacement) < 1e-10f)
                return index;
        }

        int recovered = lookup.Find(position, triangles[index].layerId, triangles, vertices);
        return recovered >= 0 ? recovered : index;
    }

    private static int GetNeighbor(NavTriangle triangle, int edge, int index,
        NativeArray<NavTriangle> triangles, NativeArray<int> flowNeighbors)
    {
        int next = triangle.neighbors[edge];
        if (next >= 0 && flowNeighbors.IsCreated && triangles[next].layerId != triangle.layerId &&
            flowNeighbors[index] != next)
            return -1;

        return next;
    }
}
