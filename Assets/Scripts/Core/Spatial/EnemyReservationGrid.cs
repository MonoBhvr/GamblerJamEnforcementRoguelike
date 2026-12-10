using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

internal struct EnemyReservationGrid : IDisposable
{
    private NativeArray<int> _heads;
    private NativeArray<int> _next;
    private NativeArray<int> _previous;
    private float2 _origin;
    private int2 _dimensions;
    private float _cellSize;
    private float _minimumSpacing;
    private NativeArray<float> _extents;
    private NativeArray<int> _landings;
    private int _capacity;

    public bool isCreated => _heads.IsCreated;

    public EnemyReservationGrid(in SpatialGridData grid, int capacity, float minimumSpacing)
    {
        _heads = new NativeArray<int>(grid.cellCounts.Length, Allocator.Persistent);
        _next = new NativeArray<int>(checked(capacity * 2), Allocator.Persistent);
        _previous = new NativeArray<int>(checked(capacity * 2), Allocator.Persistent);
        _extents = new NativeArray<float>(2, Allocator.Persistent);
        _landings = new NativeArray<int>(1, Allocator.Persistent);
        _capacity = capacity;
        _origin = grid.worldMin;
        _dimensions = grid.gridDims;
        _cellSize = grid.cellSize;
        _minimumSpacing = minimumSpacing;
    }

    public void Rebuild(NativeArray<int> cellKeys, NativeArray<float> radii, NativeArray<EnemyLayerJump> jumps = default)
    {
        for (int cell = 0; cell < _heads.Length; cell++)
            _heads[cell] = -1;
        _extents[0] = 0f;
        _extents[1] = 0f;
        _landings[0] = 0;
        for (int i = 0; i < cellKeys.Length; i++)
        {
            Add(i, cellKeys[i], radii[i]);
            if (jumps.IsCreated && jumps[i].active)
                AddLanding(i, jumps[i], radii[i]);
        }
    }

    public void AddLanding(int index, EnemyLayerJump jump, float radius)
    {
        int cell = SpatialGridData.GetCellKey(jump.landing, _origin, _cellSize, _dimensions);
        Add(_capacity + index, cell, radius);
        _landings[0]++;
        _extents[1] = math.max(_extents[1], math.distance(jump.takeoff, jump.landing));
    }

    public void RemoveLanding(int index, EnemyLayerJump jump)
    {
        int cell = SpatialGridData.GetCellKey(jump.landing, _origin, _cellSize, _dimensions);
        Remove(_capacity + index, cell);
        _landings[0]--;
    }

    public void Add(int index, int cell, float radius)
    {
        int first = _heads[cell];
        _next[index] = first;
        _previous[index] = -1;
        if (first >= 0)
            _previous[first] = index;
        _heads[cell] = index;
        _extents[0] = math.max(_extents[0], radius);
    }

    public void Move(int index, int oldCell, int newCell, float radius)
    {
        if (oldCell == newCell)
            return;

        Remove(index, oldCell);
        Add(index, newCell, radius);
    }

    private void Remove(int index, int cell)
    {
        int previous = _previous[index];
        int next = _next[index];
        if (previous >= 0)
            _next[previous] = next;
        else
            _heads[cell] = next;
        if (next >= 0)
            _previous[next] = previous;
    }

    public bool CanPassLandings(float2 start, float2 end, ushort layer, float radius, int excluded,
        NativeArray<float3> positions, NativeArray<ushort> layers, NativeArray<float> radii,
        NativeArray<EnemyLayerJump> jumps) => _landings[0] <= 0 ||
        CanReserve(start, end, layer, radius, excluded, positions, layers, radii, jumps, true);

    public bool CanReserve(float2 start, float2 end, ushort layer, float radius, int excluded,
        NativeArray<float3> positions, NativeArray<ushort> layers, NativeArray<float> radii,
        NativeArray<EnemyLayerJump> jumps = default, bool landingOnly = false)
    {
        float extent = math.max(_minimumSpacing, radius + _extents[0]) + _extents[1];
        int2 min = SpatialGridData.GetCell(math.min(start, end) - extent, _origin, _cellSize, _dimensions);
        int2 max = SpatialGridData.GetCell(math.max(start, end) + extent, _origin, _cellSize, _dimensions);
        for (int y = min.y; y <= max.y; y++)
        for (int x = min.x; x <= max.x; x++)
        {
            for (int i = _heads[y * _dimensions.x + x]; i >= 0; i = _next[i])
            {
                bool landing = i >= _capacity;
                if (landingOnly && !landing)
                    continue;
                int owner = landing ? i - _capacity : i;
                if (owner == excluded)
                    continue;

                var jump = landing ? jumps[owner] : default;
                if ((landing ? jump.destinationLayer : layers[owner]) != layer)
                    continue;
                float spacing = math.max(_minimumSpacing, radius + radii[owner]);
                float distance = landing
                    ? SegmentDistanceSq(start, end, jump.takeoff, jump.landing)
                    : math.distancesq(positions[owner].xz, NavGeometry.Project(positions[owner].xz, start, end));
                if (distance < spacing * spacing)
                    return false;
            }
        }

        return true;
    }

    private static float SegmentDistanceSq(float2 a, float2 b, float2 c, float2 d)
    {
        if (NavGeometry.Cross(a, b, c) * NavGeometry.Cross(a, b, d) < 0d &&
            NavGeometry.Cross(c, d, a) * NavGeometry.Cross(c, d, b) < 0d)
            return 0f;

        float first = math.min(math.distancesq(a, NavGeometry.Project(a, c, d)),
            math.distancesq(b, NavGeometry.Project(b, c, d)));
        float second = math.min(math.distancesq(c, NavGeometry.Project(c, a, b)),
            math.distancesq(d, NavGeometry.Project(d, a, b)));
        return math.min(first, second);
    }

    public void Dispose()
    {
        _heads.Dispose();
        _next.Dispose();
        _previous.Dispose();
        _extents.Dispose();
        _landings.Dispose();
    }
}

internal struct EnemyMoveCandidate
{
    public float3 position;
    public int triangle;
    public ushort layer;
    public EnemyLayerJump jump;
}

[BurstCompile]
internal struct ReserveEnemyMovementJob : IJob
{
    public EnemyReservationGrid reservations;
    public NativeArray<float3> positions;
    public NativeArray<float2> velocities;
    public NativeArray<float2> facingDirs;
    public NativeArray<int> triangles;
    public NativeArray<int> cellKeys;
    [ReadOnly] public NativeArray<EnemyMoveCandidate> candidates;
    [ReadOnly] public NativeArray<float> radii;
    public NativeArray<ushort> layers;
    public NativeArray<EnemyLayerJump> jumps;
    public float deltaTime;
    public float2 worldMin;
    public float cellSize;
    public int2 gridDims;
    public int first;
    public bool rebuild;

    public void Execute()
    {
        if (rebuild)
            reservations.Rebuild(cellKeys, radii, jumps);
        for (int step = 0; step < positions.Length; step++)
        {
            int index = first + step;
            if (index >= positions.Length)
                index -= positions.Length;

            velocities[index] = float2.zero;
            var candidate = candidates[index];
            if (candidate.triangle < 0)
                continue;

            float2 start = positions[index].xz;
            float2 end = candidate.position.xz;
            float radius = radii[index];
            ushort layer = layers[index];
            var currentJump = jumps[index];
            if (!currentJump.active)
            {
                if ((math.all(start == end) && candidate.layer == layer && !candidate.jump.active) ||
                    !reservations.CanPassLandings(start, end, layer, radius, index, positions, layers, radii, jumps))
                    continue;

                if (candidate.jump.active && !reservations.CanReserve(candidate.jump.takeoff,
                    candidate.jump.landing, candidate.jump.destinationLayer, radius, index, positions, layers, radii, jumps))
                    continue;
                if (layer != candidate.layer && !reservations.CanPassLandings(end, end, candidate.layer, radius, index,
                    positions, layers, radii, jumps))
                    continue;
            }

            if (currentJump.active && !candidate.jump.active)
                reservations.RemoveLanding(index, currentJump);

            int cell = SpatialGridData.GetCellKey(end, worldMin, cellSize, gridDims);
            reservations.Move(index, cellKeys[index], cell, radius);
            positions[index] = candidate.position;
            triangles[index] = candidate.triangle;
            cellKeys[index] = cell;
            layers[index] = candidate.layer;
            jumps[index] = candidate.jump;
            if (!currentJump.active && candidate.jump.active)
                reservations.AddLanding(index, candidate.jump, radius);

            float2 velocity = deltaTime > 0f ? (end - start) / deltaTime : float2.zero;
            velocities[index] = velocity;
            if (math.lengthsq(velocity) > 1e-4f)
                facingDirs[index] = math.normalize(velocity);
        }
    }
}
