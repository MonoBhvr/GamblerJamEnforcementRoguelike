using System;
using Unity.Collections;
using Unity.Mathematics;

public struct SpatialGridData : IDisposable
{
    public float2 worldMin;
    public float cellSize;
    public int2 gridDims;
    public NativeArray<int> cellCounts;
    public NativeArray<int> cellOffsets;
    public NativeArray<int> entityCellKeys;
    public NativeArray<int> sortedEntityIndices;
    public NativeArray<float2> sortedPositions;
    public NativeArray<float> sortedRadii;
    public NativeArray<ushort> sortedLayers;
    public NativeReference<float> maxRadius;
    internal NativeArray<int> writeCursors;

    public SpatialGridData(float2 worldMin, float2 worldMax, float cellSize, int capacity)
    {
        this.worldMin = worldMin;
        this.cellSize = math.max(0.01f, cellSize);
        gridDims = math.max(1, (int2)math.ceil((worldMax - worldMin) / this.cellSize));
        int cells = checked(gridDims.x * gridDims.y);
        cellCounts = new NativeArray<int>(cells, Allocator.Persistent);
        cellOffsets = new NativeArray<int>(cells + 1, Allocator.Persistent);
        entityCellKeys = new NativeArray<int>(capacity, Allocator.Persistent);
        sortedEntityIndices = new NativeArray<int>(capacity, Allocator.Persistent);
        sortedPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
        sortedRadii = new NativeArray<float>(capacity, Allocator.Persistent);
        sortedLayers = new NativeArray<ushort>(capacity, Allocator.Persistent);
        maxRadius = new NativeReference<float>(Allocator.Persistent);
        writeCursors = new NativeArray<int>(cells, Allocator.Persistent);
    }

    public int2 GetCell(float2 position) => GetCell(position, worldMin, cellSize, gridDims);

    internal static int2 GetCell(float2 position, float2 origin, float size, int2 dimensions) =>
        math.clamp((int2)math.floor((position - origin) / size), 0, dimensions - 1);

    internal static int GetCellKey(float2 position, float2 origin, float size, int2 dimensions)
    {
        int2 cell = GetCell(position, origin, size, dimensions);
        return cell.x + cell.y * dimensions.x;
    }

    public int GetCellKey(float2 position) => GetCellKey(position, worldMin, cellSize, gridDims);

    public void Dispose()
    {
        cellCounts.Dispose();
        cellOffsets.Dispose();
        entityCellKeys.Dispose();
        sortedEntityIndices.Dispose();
        sortedPositions.Dispose();
        sortedRadii.Dispose();
        sortedLayers.Dispose();
        writeCursors.Dispose();
        maxRadius.Dispose();
    }
}
