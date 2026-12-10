using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

[BurstCompile]
internal struct ReverseDijkstraFlowFieldJob : IJob
{
    [ReadOnly] public NativeArray<NavTriangle> triangles;
    [ReadOnly] public NativeArray<float2> vertices;
    [ReadOnly] public NativeArray<float> heights;
    public NativeArray<float> integrationCosts;
    public NativeArray<float2> flowTargetPoints;
    public NativeArray<int> nextTriangles;
    public NativeArray<int> heap;
    public NativeArray<int> heapSlots;
    public int targetTriangle;
    public float2 targetPosition;
    public float portalMargin;
    public float layerTransitionCost;

    private int _count;

    public void Execute()
    {
        for (int i = 0; i < triangles.Length; i++)
        {
            integrationCosts[i] = float.MaxValue;
            nextTriangles[i] = -1;
            heapSlots[i] = -1;
        }
        if (targetTriangle < 0)
            return;

        _count = 0;
        integrationCosts[targetTriangle] = 0f;
        flowTargetPoints[targetTriangle] = targetPosition;
        UpdateHeap(targetTriangle);
        while (_count > 0)
        {
            int index = Pop();
            var triangle = triangles[index];
            float2 target = flowTargetPoints[index];
            for (int e = 0; e < 3; e++)
            {
                int neighbor = triangle.neighbors[e];
                if (neighbor < 0 || heapSlots[neighbor] == -2)
                    continue;
                float2 a = vertices[triangle.vertices[e]];
                float2 b = vertices[triangle.vertices[(e + 1) % 3]];
                float2 portal = NavGeometry.Project(target, a, b, portalMargin);
                float distance = math.max(0.00001f, math.distance(target, portal));
                ushort layer = triangles[neighbor].layerId;
                if (triangle.layerId != layer)
                    distance += layerTransitionCost + math.abs(heights[triangle.layerId] - heights[layer]);
                float cost = integrationCosts[index] + distance;
                if (cost >= integrationCosts[neighbor])
                    continue;
                integrationCosts[neighbor] = cost;
                flowTargetPoints[neighbor] = portal;
                nextTriangles[neighbor] = index;
                UpdateHeap(neighbor);
            }
        }
    }

    private bool ComesFirst(int a, int b)
    {
        float aCost = integrationCosts[a];
        float bCost = integrationCosts[b];
        return aCost < bCost || (aCost == bCost && a < b);
    }

    private void UpdateHeap(int index)
    {
        int slot = heapSlots[index];
        if (slot < 0)
            slot = _count++;
        while (slot > 0)
        {
            int parent = (slot - 1) / 2;
            if (!ComesFirst(index, heap[parent]))
                break;
            heap[slot] = heap[parent];
            heapSlots[heap[slot]] = slot;
            slot = parent;
        }
        heap[slot] = index;
        heapSlots[index] = slot;
    }

    private int Pop()
    {
        int first = heap[0];
        int last = heap[--_count];
        heapSlots[first] = -2;
        if (_count == 0)
            return first;

        int slot = 0;
        while (slot * 2 + 1 < _count)
        {
            int child = slot * 2 + 1;
            if (child + 1 < _count && ComesFirst(heap[child + 1], heap[child]))
                child++;
            if (!ComesFirst(heap[child], last))
                break;
            heap[slot] = heap[child];
            heapSlots[heap[slot]] = slot;
            slot = child;
        }
        heap[slot] = last;
        heapSlots[last] = slot;
        return first;
    }
}
