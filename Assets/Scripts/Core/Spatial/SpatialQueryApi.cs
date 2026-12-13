using Unity.Collections;
using Unity.Mathematics;

public static class SpatialQueryApi
{
    public static void QueryRadius(in SpatialGridData grid, float2 center, float radius, ushort layer,
        ref NativeList<int> results)
    {
        results.Clear();
        int2 min = grid.GetCell(center - radius);
        int2 max = grid.GetCell(center + radius);
        float radiusSq = radius * radius;
        for (int y = min.y; y <= max.y; y++)
        for (int x = min.x; x <= max.x; x++)
        {
            int cell = y * grid.gridDims.x + x;
            for (int i = grid.cellOffsets[cell]; i < grid.cellOffsets[cell + 1]; i++)
                if (grid.sortedLayers[i] == layer && math.distancesq(center, grid.sortedPositions[i]) <= radiusSq)
                    results.Add(grid.sortedEntityIndices[i]);
        }
    }

    public static void QueryChain(in SpatialGridData grid, float2 center, float radius, ushort layer, int hops,
        int excludedIndex, ref FixedList64Bytes<int> results)
    {
        results.Clear();
        float radiusSq = radius * radius;
        for (int hop = 0; hop < math.min(hops, results.Capacity); hop++)
        {
            int2 min = grid.GetCell(center - radius);
            int2 max = grid.GetCell(center + radius);
            int best = -1;
            int bestSlot = -1;
            float bestDistance = radiusSq;
            for (int y = min.y; y <= max.y; y++)
            for (int x = min.x; x <= max.x; x++)
            {
                int cell = y * grid.gridDims.x + x;
                for (int i = grid.cellOffsets[cell]; i < grid.cellOffsets[cell + 1]; i++)
                {
                    int index = grid.sortedEntityIndices[i];
                    if (index == excludedIndex || grid.sortedLayers[i] != layer)
                        continue;
                    float distance = math.distancesq(center, grid.sortedPositions[i]);
                    if (distance > bestDistance || (distance == bestDistance && best >= 0 && index >= best) ||
                        results.Contains(index))
                        continue;
                    best = index;
                    bestSlot = i;
                    bestDistance = distance;
                }
            }

            if (best < 0)
                break;
            results.Add(best);
            center = grid.sortedPositions[bestSlot];
        }
    }

    public static int QueryProjectile(in SpatialGridData grid, float2 start, float2 end, float radius,
        ushort layer, int excludedIndex) => QueryProjectile(grid, start, end, radius, layer, excludedIndex, false);

    public static int QueryProjectileAnyLayer(in SpatialGridData grid, float2 start, float2 end, float radius)
        => QueryProjectile(grid, start, end, radius, 0, -1, true);

    private static int QueryProjectile(in SpatialGridData grid, float2 start, float2 end, float radius,
        ushort layer, int excludedIndex, bool anyLayer)
    {
        float extent = radius + grid.maxRadius.Value;
        int2 min = grid.GetCell(math.min(start, end) - extent);
        int2 max = grid.GetCell(math.max(start, end) + extent);
        float2 travel = end - start;
        float travelSq = math.lengthsq(travel);
        float bestTime = 1f;
        int best = -1;
        for (int y = min.y; y <= max.y; y++)
        for (int x = min.x; x <= max.x; x++)
        {
            int cell = y * grid.gridDims.x + x;
            for (int i = grid.cellOffsets[cell]; i < grid.cellOffsets[cell + 1]; i++)
            {
                int index = grid.sortedEntityIndices[i];
                if (index == excludedIndex || (!anyLayer && grid.sortedLayers[i] != layer))
                    continue;

                float2 offset = start - grid.sortedPositions[i];
                float combined = radius + grid.sortedRadii[i];
                float c = math.lengthsq(offset) - combined * combined;
                float time = 0f;
                if (c > 0f)
                {
                    float b = math.dot(offset, travel);
                    float discriminant = b * b - travelSq * c;
                    if (travelSq <= 0f || b >= 0f || discriminant < 0f)
                        continue;
                    time = c / (-b + math.sqrt(discriminant));
                }

                if (time > bestTime || (time == bestTime && best >= 0 && index >= best))
                    continue;
                bestTime = time;
                best = index;
            }
        }
        return best;
    }

}
