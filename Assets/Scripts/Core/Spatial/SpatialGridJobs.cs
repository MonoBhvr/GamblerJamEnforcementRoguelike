using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

[BurstCompile]
internal struct AssignCellKeysJob : IJobParallelFor
{
    [ReadOnly] public NativeArray<float3> positions;
    [WriteOnly] public NativeArray<int> keys;
    public float2 worldMin;
    public float cellSize;
    public int2 gridDims;

    public void Execute(int index)
    {
        int2 cell = math.clamp((int2)math.floor((positions[index].xz - worldMin) / cellSize), 0, gridDims - 1);
        keys[index] = cell.y * gridDims.x + cell.x;
    }
}

[BurstCompile]
internal struct BuildOffsetsAndScatterJob : IJob
{
    [ReadOnly] public NativeArray<float3> positions;
    [ReadOnly] public NativeArray<float> radii;
    [ReadOnly] public NativeArray<ushort> layers;
    [ReadOnly] public NativeArray<byte> aggro;
    [ReadOnly] public NativeArray<int> keys;
    public NativeArray<int> counts;
    public NativeArray<int> offsets;
    public NativeArray<int> cursors;
    [WriteOnly] public NativeArray<int> indices;
    [WriteOnly] public NativeArray<float2> sortedPositions;
    [WriteOnly] public NativeArray<float> sortedRadii;
    [WriteOnly] public NativeArray<ushort> sortedLayers;
    [WriteOnly] public NativeReference<float> maxRadius;
    [WriteOnly] public NativeReference<int> aggroCount;

    public void Execute()
    {
        for (int i = 0; i < positions.Length; i++)
        {
            int key = keys[i];
            counts[key] = counts[key] + 1;
        }

        int total = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            offsets[i] = total;
            cursors[i] = total;
            total += counts[i];
            counts[i] = 0;
        }
        offsets[counts.Length] = total;
        float largestRadius = 0f;
        int chasing = 0;

        for (int i = 0; i < positions.Length; i++)
        {
            int key = keys[i];
            int destination = cursors[key];
            cursors[key] = destination + 1;
            indices[destination] = i;
            sortedPositions[destination] = positions[i].xz;
            float radius = radii[i];
            sortedRadii[destination] = radius;
            largestRadius = math.max(largestRadius, radius);
            sortedLayers[destination] = layers[i];
            chasing += aggro[i];
        }
        maxRadius.Value = largestRadius;
        aggroCount.Value = chasing;
    }
}
