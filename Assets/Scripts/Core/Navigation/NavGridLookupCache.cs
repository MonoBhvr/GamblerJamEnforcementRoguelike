using System;
using Unity.Collections;
using Unity.Mathematics;

internal sealed class NavGridLookupCache : IDisposable
{
    public const int CellsPerAxis = 4;
    public const int CellsPerChunk = CellsPerAxis * CellsPerAxis;

    public NativeArray<int2> cells;
    public NativeList<int> triangles = new(Allocator.Persistent);

    public readonly float2 origin;
    public readonly int2 dims;
    public readonly float size;

    public NavGridLookupCache(float2 origin, int2 dims, float size, int chunkCount)
    {
        this.origin = origin;
        this.dims = dims;
        this.size = size;
        cells = new NativeArray<int2>(checked(chunkCount * CellsPerChunk), Allocator.Persistent);
    }

    public NavGridLookup AsLookup() => new()
    {
        origin = origin,
        dims = dims,
        size = size,
        cells = cells,
        indices = triangles.AsArray()
    };

    public void Build(int id, float2 min, NavChunkMeta chunk, NativeArray<NavTriangle> navTriangles,
        NativeArray<float2> vertices)
    {
        float cellSize = size / CellsPerAxis;
        for (int cell = 0; cell < CellsPerChunk; cell++)
        {
            float2 lower = min + cellSize * new float2(cell % CellsPerAxis, cell / CellsPerAxis);
            float2 upper = lower + cellSize;
            int start = triangles.Length;
            for (int t = chunk.triSlotStart; t < chunk.triSlotStart + chunk.triCount; t++)
                if (Overlaps(navTriangles[t], vertices, lower, upper))
                    triangles.Add(t);
            cells[id * CellsPerChunk + cell] = new int2(start, triangles.Length - start);
        }
    }

    private static bool Overlaps(NavTriangle triangle, NativeArray<float2> points, float2 min, float2 max)
    {
        float2 a = points[triangle.vertices.x];
        float2 b = points[triangle.vertices.y];
        float2 c = points[triangle.vertices.z];
        return math.all(math.max(a, math.max(b, c)) >= min - NavGeometry.Epsilon) &&
            math.all(math.min(a, math.min(b, c)) <= max + NavGeometry.Epsilon);
    }

    public void Dispose()
    {
        cells.Dispose();
        triangles.Dispose();
    }
}

internal struct NavGridLookup
{
    public float2 origin;
    public int2 dims;
    public float size;
    [ReadOnly] public NativeArray<int2> cells;
    [ReadOnly] public NativeArray<int> indices;

    public int Find(float2 point, ushort layer, NativeArray<NavTriangle> triangles, NativeArray<float2> vertices)
    {
        int2 dimsInCells = dims * NavGridLookupCache.CellsPerAxis;
        int2 cell = (int2)math.floor((point - origin) * (NavGridLookupCache.CellsPerAxis / size));
        if (math.any(cell < -1) || math.any(cell > dimsInCells) ||
            layer >= cells.Length / (dims.x * dims.y * NavGridLookupCache.CellsPerChunk))
            return -1;

        cell = math.clamp(cell, 0, dimsInCells - 1);
        int2 range = GetRange(cell, layer);
        for (int j = range.x; j < range.x + range.y; j++)
        {
            int index = indices[j];
            var triangle = triangles[index];
            if (NavGeometry.Contains(point, vertices[triangle.vertices.x], vertices[triangle.vertices.y],
                vertices[triangle.vertices.z]))
                return index;
        }
        return -1;
    }

    public int FindNearest(ref float2 point, ushort layer, NativeArray<NavTriangle> triangles,
        NativeArray<float2> vertices, float radius)
    {
        int axis = NavGridLookupCache.CellsPerAxis;
        if (layer >= cells.Length / (dims.x * dims.y * NavGridLookupCache.CellsPerChunk))
            return -1;
        int2 dimsInCells = dims * axis;
        float step = size / axis;
        int2 center = math.clamp((int2)math.floor((point - origin) / step), 0, dimsInCells - 1);
        float bestDistance = float.MaxValue;
        float2 projected = point;
        int best = -1;
        int maxRing = math.cmax(dimsInCells);
        for (int ring = 0; ring < maxRing; ring++)
        {
            int2 min = math.max(0, center - ring);
            int2 max = math.min(dimsInCells - 1, center + ring);
            for (int y = min.y; y <= max.y; y++)
            for (int x = min.x; x <= max.x; x++)
            {
                if (math.cmax(math.abs(new int2(x, y) - center)) != ring)
                    continue;
                int2 range = GetRange(new int2(x, y), layer);
                for (int j = range.x; j < range.x + range.y; j++)
                {
                    int index = indices[j];
                    var triangle = triangles[index];
                    for (int edge = 0; edge < 3; edge++)
                    {
                        float2 a = vertices[triangle.vertices[edge]];
                        float2 b = vertices[triangle.vertices[(edge + 1) % 3]];
                        float2 nearest = NavGeometry.Project(point, a, b);
                        float distance = math.distancesq(nearest, point);
                        if (distance >= bestDistance)
                            continue;

                        float2 inward = math.normalizesafe(triangle.centroid - nearest);
                        float2 adjusted = nearest + inward * math.max(radius, NavGeometry.Epsilon);
                        bestDistance = distance;
                        best = index;
                        projected = NavGeometry.Contains(adjusted, vertices[triangle.vertices.x],
                            vertices[triangle.vertices.y], vertices[triangle.vertices.z])
                            ? adjusted : math.lerp(nearest, triangle.centroid, 0.01f);
                    }
                }
            }

            if (best < 0)
                continue;
            float2 distanceToMin = point - (origin + (float2)min * step);
            float2 distanceToMax = origin + (float2)(max + 1) * step - point;
            float outside = float.MaxValue;
            if (min.x > 0) outside = math.min(outside, distanceToMin.x);
            if (min.y > 0) outside = math.min(outside, distanceToMin.y);
            if (max.x + 1 < dimsInCells.x) outside = math.min(outside, distanceToMax.x);
            if (max.y + 1 < dimsInCells.y) outside = math.min(outside, distanceToMax.y);
            if (outside >= 0f && outside >= math.sqrt(bestDistance))
                break;
        }
        point = projected;
        return best;
    }

    private int2 GetRange(int2 cell, ushort layer)
    {
        int axis = NavGridLookupCache.CellsPerAxis;
        int2 chunk = cell / axis;
        int2 local = cell - chunk * axis;
        int id = chunk.x + chunk.y * dims.x + layer * dims.x * dims.y;
        return cells[id * NavGridLookupCache.CellsPerChunk + local.y * axis + local.x];
    }
}
