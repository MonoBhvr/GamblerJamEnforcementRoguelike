using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

internal struct EnemyLayerJump
{
    public float2 takeoff;
    public float2 landing;
    public float fromHeight;
    public float toHeight;
    public float elapsed;
    public float duration;
    public int destinationTriangle;
    public ushort destinationLayer;

    public bool active => duration > 0f;

    public float3 Advance(float deltaTime, out bool crossedEdge, out bool landed)
    {
        elapsed = math.min(elapsed + deltaTime, duration);
        float progress = elapsed / duration;
        float rise = toHeight - fromHeight;
        float horizontal = rise > 0f ? math.saturate((progress - 0.55f) / 0.45f) : progress;
        crossedEdge = horizontal > 0f;
        landed = elapsed >= duration;
        float lift = rise > 0f ? 0.08f + rise * 0.6f : 0.08f;
        float height = math.lerp(fromHeight, toHeight, progress) + 4f * lift * progress * (1f - progress);
        float2 position = math.lerp(takeoff, landing, horizontal);
        return new float3(position.x, height, position.y);
    }
}

[BurstCompile]
internal struct EnemyMovementAndNavJob : IJobParallelFor
{
    private const float MaxSeparationCorrection = 0.4f;

    public NativeArray<float3> positions;
    public NativeArray<float2> velocities;
    public NativeArray<float2> facingDirs;
    public NativeArray<int> currentTriIndices;
    [WriteOnly] public NativeArray<int> currentCellKeys;
    [WriteOnly] public NativeArray<EnemyMoveCandidate> candidates;
    public bool reserveMovement;
    public NativeArray<ushort> layerIds;
    public NativeArray<EnemyLayerJump> layerJumps;
    [ReadOnly] public NativeArray<float> radii;
    [ReadOnly] public NativeArray<float> moveSpeeds;
    public NativeArray<byte> aggro;
    public float aggroRangeSq;
    public int flowTriangle;
    [ReadOnly] public NativeArray<NavTriangle> triangles;
    [ReadOnly] public NativeArray<float2> vertices;
    [ReadOnly] public NativeArray<float> heights;
    [ReadOnly] public NativeArray<float2> flowTargets;
    [ReadOnly] public NativeArray<int> nextTriangles;
    [ReadOnly] public NativeArray<int> cellKeys;
    [ReadOnly] public NativeArray<int> cellOffsets;
    [ReadOnly] public NativeArray<int> sortedIndices;
    [ReadOnly] public NativeArray<float2> sortedPositions;
    [ReadOnly] public NativeArray<float> sortedRadii;
    [ReadOnly] public NativeArray<ushort> sortedLayers;
    [ReadOnly] public NativeReference<float> maxRadius;
    public NavGridLookup lookup;
    public float2 targetPosition;
    public int targetTriangle;
    public int2 gridDims;
    public float2 worldMin;
    public float cellSize;
    public int maxNeighbors;
    public float deltaTime;
    public float separationWeight;
    public float minimumSpacing;
    public float pushMargin;
    public float maxSeparationSpeed;

    public void Execute(int index)
    {
        float3 worldPosition = positions[index];
        float2 position = worldPosition.xz;
        ushort layer = layerIds[index];
        float radius = radii[index];
        int triangle = currentTriIndices[index];
        if (aggro[index] == 0 && math.distancesq(position, targetPosition) <= aggroRangeSq)
            aggro[index] = 1;
        var jump = layerJumps[index];
        if (jump.active)
        {
            float3 airborne = jump.Advance(deltaTime, out bool crossed, out bool landed);
            int destinationTriangle = crossed ? jump.destinationTriangle : triangle;
            ushort destinationLayer = crossed ? jump.destinationLayer : layer;
            CommitCandidate(index, worldPosition.xz, airborne, destinationTriangle, destinationLayer,
                landed ? default : jump);
            return;
        }
        if (triangle < 0)
        {
            triangle = lookup.Find(position, layer, triangles, vertices);
            if (triangle < 0)
                triangle = lookup.FindNearest(ref position, layer, triangles, vertices, radius);
            if (triangle < 0)
            {
                if (reserveMovement)
                {
                    candidates[index] = new EnemyMoveCandidate { triangle = -1 };
                    return;
                }
                velocities[index] = float2.zero;
                currentTriIndices[index] = -1;
                return;
            }
        }

        float2 flow = float2.zero;
        if (aggro[index] == 0)
            flow = float2.zero;
        else if (triangle == targetTriangle || (triangle == flowTriangle && nextTriangles[triangle] < 0))
        {
            float2 delta = targetPosition - position;
            flow = delta / math.max(math.length(delta), math.max(0.001f, moveSpeeds[index] * deltaTime));
        }
        else if (nextTriangles[triangle] >= 0)
        {
            float2 waypoint = flowTargets[triangle];
            float2 across = math.normalizesafe(triangles[nextTriangles[triangle]].centroid - waypoint);
            flow = math.normalizesafe(waypoint + across * 0.002f - position);
        }

        float2 start = position;
        float2 velocity = flow * moveSpeeds[index] + GetSeparationVelocity(index, worldPosition.xz, radius, layer);
        triangle = MeshWalker.Walk(ref position, velocity * deltaTime, triangle, radius, triangles, vertices,
            lookup, out int transition, nextTriangles);
        if (transition >= 0)
        {
            var next = triangles[transition];
            float nextHeight = heights[next.layerId];
            float rise = nextHeight - heights[layer];
            if (math.abs(rise) <= NavGeometry.Epsilon)
            {
                triangle = transition;
                layer = next.layerId;
            }
            else
            {
                float2 inward = next.centroid - position;
                float clearance = math.min(0.24f, math.max(0.10f, radius + 0.04f));
                float2 landing = position + inward * math.min(1f, clearance / math.max(math.length(inward), 0.001f));
                jump = new EnemyLayerJump
                {
                    takeoff = position,
                    landing = landing,
                    fromHeight = heights[layer],
                    toHeight = nextHeight,
                    duration = 0.32f + math.abs(rise) * 0.13f,
                    destinationTriangle = transition,
                    destinationLayer = next.layerId
                };
            }
        }

        CommitCandidate(index, start, new float3(position.x, heights[layer], position.y), triangle, layer, jump);
    }

    private void CommitCandidate(int index, float2 start, float3 destination, int triangle, ushort layer,
        EnemyLayerJump jump)
    {
        if (reserveMovement)
        {
            candidates[index] = new EnemyMoveCandidate
            {
                position = destination, triangle = triangle, layer = layer, jump = jump
            };
            return;
        }

        float2 velocity = deltaTime > 0f ? (destination.xz - start) / deltaTime : float2.zero;
        if (math.lengthsq(velocity) > 1e-4f)
            facingDirs[index] = math.normalize(velocity);

        positions[index] = destination;
        currentCellKeys[index] = SpatialGridData.GetCellKey(destination.xz, worldMin, cellSize, gridDims);
        velocities[index] = velocity;
        currentTriIndices[index] = triangle;
        layerIds[index] = layer;
        layerJumps[index] = jump;
    }

    internal float2 GetSeparationVelocity(int index, float2 position, float radius, ushort layer)
    {
        if (separationWeight <= 0f || maxSeparationSpeed <= 0f)
            return float2.zero;

        int key = cellKeys[index];
        int2 cell = new(key % gridDims.x, key / gridDims.x);
        float reach = math.max(minimumSpacing, radius + maxRadius.Value) + pushMargin;
        int2 min = SpatialGridData.GetCell(position - reach, worldMin, cellSize, gridDims);
        int2 max = SpatialGridData.GetCell(position + reach, worldMin, cellSize, gridDims);
        int evaluated = 0;
        float contacts = 0f;
        float2 force = AccumulateCell(index, key, position, radius, layer, ref evaluated, ref contacts);
        for (int y = min.y; y <= max.y && evaluated < maxNeighbors; y++)
        for (int x = min.x; x <= max.x && evaluated < maxNeighbors; x++)
        {
            if (x == cell.x && y == cell.y)
                continue;

            force += AccumulateCell(index, y * gridDims.x + x, position, radius, layer, ref evaluated, ref contacts);
        }

        if (contacts <= 0f)
            return float2.zero;

        float weight = separationWeight;
        if (minimumSpacing > 0f)
        {
            float correction = deltaTime * contacts * weight;
            weight /= math.max(1f, correction / MaxSeparationCorrection);
        }
        float2 velocity = force * weight;
        return velocity * math.min(1f, maxSeparationSpeed / math.max(0.0001f, math.length(velocity)));
    }

    private float2 AccumulateCell(int index, int cell, float2 position, float radius, ushort layer,
        ref int evaluated, ref float contacts)
    {
        int begin = cellOffsets[cell];
        int count = cellOffsets[cell + 1] - begin;
        int start = count > 0 ? (int)(math.hash(new int2(index, cell)) % (uint)count) : 0;
        float2 force = float2.zero;
        for (int i = 0; i < count && evaluated < maxNeighbors; i++, evaluated++)
        {
            int sorted = begin + (start + i) % count;
            int other = sortedIndices[sorted];
            if (other == index || sortedLayers[sorted] != layer)
                continue;

            float2 delta = position - sortedPositions[sorted];
            float distanceSq = math.lengthsq(delta);
            float pushDistance = math.max(minimumSpacing, radius + sortedRadii[sorted]) + pushMargin;
            if (distanceSq >= pushDistance * pushDistance)
                continue;

            float distance = math.sqrt(distanceSq);
            float2 direction;
            if (distance > 1e-5f)
                direction = delta / distance;
            else
            {
                uint seed = math.hash(new int2(math.min(index, other), math.max(index, other)));
                math.sincos((seed & 65535u) * (2f * math.PI / 65536f), out float sin, out float cos);
                direction = new float2(cos, sin) * (index < other ? 1f : -1f);
            }
            float overlap = pushDistance - distance;
            float contact = pushMargin > 0f ? math.saturate(overlap / pushMargin) : 1f;
            contacts += contact;
            float push = overlap - math.min(overlap, pushMargin) * (1f - 0.5f * contact);
            force += direction * push;
        }
        return force;
    }
}
