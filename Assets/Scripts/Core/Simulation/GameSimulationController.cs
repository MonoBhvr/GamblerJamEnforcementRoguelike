using System;
using System.Collections.Generic;
using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = Unity.Mathematics.Random;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class GameSimulationController : MonoBehaviour, HybridWorld.ICasterSource
{
    public LayeredTerrain terrain;
    public Transform target;
    public Vector3 targetFootOffset;
    public Camera mainCamera;
    public Shader spriteShader;
    public bool useRectangleSprites;
    public Texture2DArray spriteAtlas;
    public Texture2D[] spriteSheets;
    public SpriteClip[] spriteClips;
    public IndirectSpriteActor[] spriteActors;
    public EnemyArchetypeData[] enemyArchetypes;
    public GameObject enemyProjectilePrefab;
    [Min(0)] public int spareEnemyCapacity = 64;
    [Min(1)] public int actorCapacity = 32;
    [Min(1f)] public float chunkSize = 16f;
    [Min(0.01f)] public float cellSize = 0.75f;
    [Min(0.5f)] public float maxNavTriangleArea = 10f;
    [Range(0f, 35f)] public float targetNavTriangleAngle = 24f;
    [Min(0.1f)] public float flowRefreshCellSize = 0.75f;
    [Min(0f)] public float flowRefreshInterval = 0.2f;
    [Min(0f)] public float portalMargin = 0.14f;
    [Range(0f, 1.125f)] public float maxLayerJumpHeight = 1.125f;
    [Min(0.01f)] public float layerTransitionCost = 2.5f;
    [Min(1)] public int maxNeighbors = 20;
    [Min(0f)] public float separationWeight = 8f;
    [Min(0f)] public float maxSeparationSpeed = 2f;
    [Min(0f)] public float minimumEnemySpacing;
    [Min(0f)] public float enemyPushMargin = 0.08f;
    [Min(0)] public int initialEnemyCount;
    [Min(0f)] public float initialEnemyScale = 0.55f;
    [Min(1)] public int clusterSize = 24;
    [Min(0f)] public float clusterSpacing = 12f;
    [Min(0f)] public float clusterMinTargetDistance = 14f;
    [Min(0f)] public float aggroRange = 9f;
    public bool deferInitialSpawn;

    private TerrainNavSource _navSource;
    private bool _initialSpawnStarted;
    private int _enemyCapacity;

    private ChunkCdtBuilder _nav;
    private EnemyWorld _world;
    private CommandBuffers _commands;
    private IndirectSpriteRenderer _renderer;
    private SpriteShadowMasks _shadowMasks;
    private SpatialGridData _grid;
    private EnemyReservationGrid _reservations;
    private NativeArray<EnemyMoveCandidate> _moveCandidates;
    private readonly List<InitialSpawnPoint> _spawnPoints = new();
    private int _spawnCursor;
    private int _waitingInitialEnemies;
    private int _movementPriority;
    private bool _initialPlacement = true;
    private NativeArray<float> _costs;
    private NativeArray<float2> _flowTargets;
    private NativeArray<int> _nextTriangles;
    private NativeArray<int> _heap;
    private NativeArray<int> _heapSlots;
    private NativeQueue<Attack> _attacks;
    private NativeList<int> _radiusResults;
    private readonly List<IndirectSpriteActor> _actors = new();
    private int _targetTriangle = -2;
    private float _nextFlowTime;
    private bool _reservationsDirty = true;
    private NativeReference<int> _aggroCount;
    private NativeArray<EntityHandle> _gridHandles;
    private int _gridCount;
    private int2 _targetFlowCell;
    private float _minShadowReceiverY = float.NegativeInfinity;

    public int enemyCount => _world?.count ?? 0;
    public int waitingEnemyCount => _waitingInitialEnemies + (_commands?.spawns.Count ?? 0);
    public int visibleCount => _renderer?.visibleCount ?? 0;
    internal int submittedCount => _renderer?.submittedCount ?? 0;
    public int aggroCount { get; private set; }
    public int killedCount { get; private set; }
    public int initialEnemyTotal { get; private set; }
    public bool initialPlacementDone => _world != null && _waitingInitialEnemies == 0;
    public event Action<int, EntityHandle> Spawned;
    public event Action<Vector3> EnemyKilled;
    public static GameSimulationController Active { get; private set; }

    private struct InitialSpawnPoint
    {
        public float3 position;
        public int triangle;
    }

    private struct Attack
    {
        public float2 center;
        public float2 end;
        public bool projectile;
        public float radius;
        public float damage;
        public ushort layer;
        public int hops;
        public EntityHandle excluded;
    }

    private void Awake()
    {
        if (!Application.isPlaying)
        {
            AwakeEditPreview();
            return;
        }

        Release();
        ResolveSceneReferences();
        if (!terrain || !terrain.definition || !target || !spriteShader)
        {
            Debug.LogError($"GameSimulationController disabled: terrain={(terrain ? "ok" : "missing")}, " +
                $"definition={(terrain && terrain.definition ? "ok" : "missing")}, target={(target ? "ok" : "missing")}, " +
                $"spriteShader={(spriteShader ? "ok" : "missing")}", this);
            enabled = false;
            return;
        }

        try
        {
            var zones = FindObjectsByType<EnemySpawnZone>(FindObjectsSortMode.InstanceID);
            int capacity = 0;
            foreach (var zone in zones)
                capacity += zone.count;
            if (zones.Length == 0)
                capacity = initialEnemyCount;
            capacity += math.max(0, spareEnemyCapacity);
            _enemyCapacity = capacity;
            var source = new TerrainNavSource(terrain);
            _minShadowReceiverY = source.minY;
            _nav = new ChunkCdtBuilder(source, chunkSize, math.clamp(maxLayerJumpHeight, 0f, 1.125f),
                math.max(0.5f, maxNavTriangleArea), targetNavTriangleAngle);
            _nav.Build();
            _world = new EnemyWorld(capacity);
            _enemyAttackSystem = new EnemyAttackSystem(capacity, enemyArchetypes != null ? enemyArchetypes.Length : 0);
            _commands = new CommandBuffers();
            _grid = new SpatialGridData(source.min, source.max, cellSize, capacity);
            if (minimumEnemySpacing > 0f)
                _reservations = new EnemyReservationGrid(_grid, capacity, minimumEnemySpacing);
            _moveCandidates = new NativeArray<EnemyMoveCandidate>(_reservations.isCreated ? capacity : 1,
                Allocator.Persistent);
            int count = _nav.triangles.Length;
            _costs = new NativeArray<float>(count, Allocator.Persistent);
            _flowTargets = new NativeArray<float2>(count, Allocator.Persistent);
            _nextTriangles = new NativeArray<int>(count, Allocator.Persistent);
            _heap = new NativeArray<int>(count, Allocator.Persistent);
            _heapSlots = new NativeArray<int>(count, Allocator.Persistent);
            _attacks = new NativeQueue<Attack>(Allocator.Persistent);
            _radiusResults = new NativeList<int>(capacity, Allocator.Persistent);
            _aggroCount = new NativeReference<int>(Allocator.Persistent);
            _gridHandles = new NativeArray<EntityHandle>(capacity, Allocator.Persistent);
            _gridCount = 0;

            _actors.Capacity = math.max(1, actorCapacity);
            if (spriteActors != null)
                foreach (var actor in spriteActors)
                    RegisterActor(actor);

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                _renderer = new IndirectSpriteRenderer(spriteShader, spriteAtlas, spriteSheets, spriteClips,
                    capacity + _actors.Capacity, gameObject.layer, useRectangleSprites);

            _navSource = source;
            if (!deferInitialSpawn)
                StartInitialSpawn(initialEnemyCount, FindObjectsByType<EnemySpawnZone>(FindObjectsSortMode.InstanceID));
        }
        catch
        {
            Release();
            enabled = false;
            throw;
        }
    }

    public bool StartInitialSpawn(int count, EnemySpawnZone[] zones = null)
    {
        if (_world == null || _navSource == null || _initialSpawnStarted)
            return false;

        _initialSpawnStarted = true;
        int zoneTotal = 0;
        bool zoneMode = zones != null && zones.Length > 0;
        if (zoneMode)
            foreach (var zone in zones)
                zoneTotal += zone.count;
        int initial = math.min(_enemyCapacity, zoneMode ? zoneTotal : math.max(0, count));
        initialEnemyTotal = initial;
        if (zoneMode)
            PrepareZoneSpawnPoints(zones, initial);
        else if (_reservations.isCreated)
            PrepareInitialSpawnPoints(_navSource, initial);
        else
            SpawnInitialEnemies(initial);
        return true;
    }

    public bool TryGetRandomPoint(ref Random random, out Vector3 point, float minTargetDistance = 0f)
    {
        point = default;
        if (_nav == null || !target)
            return false;

        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        var lookup = _nav.lookup.AsLookup();
        int targetIndex = FindTargetTriangle(target.position + targetFootOffset, lookup, triangles, vertices);
        if (targetIndex < 0)
            return false;

        ushort layer = triangles[targetIndex].layerId;
        float2 targetXz = new(target.position.x, target.position.z);
        float minSq = minTargetDistance * minTargetDistance;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            var tri = triangles[random.NextInt(triangles.Length)];
            if (tri.layerId != layer)
                continue;
            float2 weights = random.NextFloat2();
            if (math.csum(weights) > 1f)
                weights = 1f - weights;
            float2 position = vertices[tri.vertices.x] * (1f - math.csum(weights)) +
                vertices[tri.vertices.y] * weights.x + vertices[tri.vertices.z] * weights.y;
            if (math.distancesq(position, targetXz) < minSq)
                continue;
            point = new Vector3(position.x, _nav.heights[layer], position.y);
            return true;
        }
        return false;
    }

    private void ResolveSceneReferences()
    {
        if (!terrain)
            terrain = FindFirstObjectByType<LayeredTerrain>();
        if (!target)
        {
            var player = FindFirstObjectByType<PlayerManager>();
            if (player)
                target = player.transform;
        }
        if (!mainCamera)
            mainCamera = Camera.main;
        if (spriteActors == null || spriteActors.Length == 0 || Array.Exists(spriteActors, actor => !actor))
            spriteActors = FindObjectsByType<IndirectSpriteActor>(FindObjectsSortMode.InstanceID);
    }

    private void AwakeEditPreview()
    {
        Release();
        ResolveSceneReferences();
        if (!spriteShader || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return;

        _actors.Capacity = math.max(1, actorCapacity);
        if (spriteActors != null)
            foreach (var actor in spriteActors)
                RegisterActor(actor);

        _renderer = new IndirectSpriteRenderer(spriteShader, spriteAtlas, spriteSheets, spriteClips,
            _actors.Capacity, gameObject.layer, useRectangleSprites);
    }

    private const int MaxShadowEnemies = 128;
    private const float ShadowEnemyRange = 24f;
    private static readonly List<(float distance, int index)> ShadowCandidates = new();

    void HybridWorld.ICasterSource.AppendBoxes(Camera camera, List<OcclusionBox> boxes)
    {
        var right = camera.transform.right;
        var up = camera.transform.up;
        var forward = Vector3.Cross(right, up);
        float width = useRectangleSprites ? 0.34f : 0.5f;
        var hybridWorld = HybridWorld.ForCamera(camera);
        _shadowMasks ??= !useRectangleSprites ? new SpriteShadowMasks(spriteClips, spriteSheets) : null;
        float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        var cameraRight = new float2(right.x, right.z);
        var cameraForward = new float2(forward.x, forward.z);
        cameraRight = math.normalizesafe(cameraRight, new float2(1f, 0f));
        cameraForward = math.normalizesafe(cameraForward, new float2(0f, 1f));
        foreach (var actor in _actors)
        {
            if (!actor || !actor.isActiveAndEnabled || actor.RenderScale <= 0f)
                continue;
            float scale = actor.RenderScale;
            if (!AppendMasked(boxes, hybridWorld, actor.clipIndex, actor.StateStart, actor.animSpeed, actor.Facing,
                    time, cameraRight, cameraForward, actor.ShadowPosition, right, up, forward, scale))
                OcclusionBox.AppendQuad(boxes, actor.ShadowPosition, right, up, forward, width * scale, scale);
        }

        if (_world == null || !_world.positions.IsCreated)
            return;
        var center = target ? target.position : camera.transform.position;
        float rangeSq = ShadowEnemyRange * ShadowEnemyRange;
        ShadowCandidates.Clear();
        var positions = _world.positions.AsArray();
        var origin = new float3(center.x, center.y, center.z);
        int worstSlot = -1;
        float worstDistance = float.PositiveInfinity;
        for (int i = 0; i < positions.Length; i++)
        {
            float distance = math.lengthsq(positions[i] - origin);
            if (distance > rangeSq)
                continue;
            if (ShadowCandidates.Count < MaxShadowEnemies)
            {
                ShadowCandidates.Add((distance, i));
                if (ShadowCandidates.Count < MaxShadowEnemies)
                    continue;
            }
            else if (distance < worstDistance)
                ShadowCandidates[worstSlot] = (distance, i);
            else
                continue;

            worstDistance = float.NegativeInfinity;
            for (int slot = 0; slot < ShadowCandidates.Count; slot++)
            {
                if (ShadowCandidates[slot].distance <= worstDistance)
                    continue;
                worstDistance = ShadowCandidates[slot].distance;
                worstSlot = slot;
            }
        }
        var scales = _world.scales.AsArray();
        foreach (var candidate in ShadowCandidates)
        {
            var position = positions[candidate.index];
            float scale = scales[candidate.index];
            var bottom = new Vector3(position.x, position.y, position.z);
            if (!AppendMasked(boxes, hybridWorld, _world.clipIndices[candidate.index],
                    _world.stateStartTimes[candidate.index], _world.animSpeeds[candidate.index],
                    _world.facingDirs[candidate.index], time, cameraRight, cameraForward, bottom, right, up, forward,
                    scale))
                OcclusionBox.AppendQuad(boxes, bottom, right, up, forward, width * scale, scale);
        }
    }

    private bool AppendMasked(List<OcclusionBox> boxes, HybridWorld hybridWorld, int clip, float stateStart,
        float speed, float2 facing, float time, float2 cameraRight, float2 cameraForward, Vector3 bottom,
        Vector3 right, Vector3 up, Vector3 forward, float scale)
    {
        if (_shadowMasks == null || hybridWorld == null || !_shadowMasks.TryGet(clip, stateStart, speed, facing, time,
                cameraRight, cameraForward, out var mask, out bool flip))
            return false;
        int offset = hybridWorld.RegisterBillboardMask(mask);
        boxes.Add(OcclusionBox.CreateBillboard(bottom, flip ? -right : right, up, -forward, Vector2.zero,
            new Rect(-0.5f * scale, 0f, scale, scale), offset));
        return true;
    }

    private void OnEnable()
    {
        Active = this;
        HybridWorld.CasterSources.Add(this);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditShadowMaskUpdate;
        UnityEditor.EditorApplication.update += EditShadowMaskUpdate;
#endif
        if (Application.isPlaying)
            return;
        if (_renderer == null)
            AwakeEditPreview();
        RenderPipelineManager.beginCameraRendering -= OnEditCameraRendering;
        RenderPipelineManager.beginCameraRendering += OnEditCameraRendering;
    }

    private void OnDisable()
    {
        if (Active == this)
            Active = null;
        HybridWorld.CasterSources.Remove(this);
        RenderPipelineManager.beginCameraRendering -= OnEditCameraRendering;
        if (!Application.isPlaying)
            Release();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditShadowMaskUpdate;
#endif
    }

#if UNITY_EDITOR
    private int _editMaskCount;

    private void EditShadowMaskUpdate()
    {
        if (Application.isPlaying || _shadowMasks == null)
            return;
        _shadowMasks.Process();
        if (_shadowMasks.readyCount != _editMaskCount)
        {
            _editMaskCount = _shadowMasks.readyCount;
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
#endif

    private void OnEditCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (Application.isPlaying || _renderer == null || !camera || camera.cameraType == CameraType.Preview)
            return;

        float time = Time.realtimeSinceStartup;
        _renderer.Prepare(camera, time);
        _renderer.Render(null, _actors, time, Time.deltaTime);
    }

    public bool RegisterActor(IndirectSpriteActor actor)
    {
        if (!actor || _actors.Count >= _actors.Capacity || _actors.Contains(actor))
            return false;
        _actors.Add(actor);
        return true;
    }

    public void UnregisterActor(IndirectSpriteActor actor) => _actors.Remove(actor);

    public bool QueueSpawn(EnemySpawn spawn, int request = 0)
    {
        if (_commands == null || spawn.layerId >= _nav.heights.Length ||
            (_renderer != null && spawn.clipIndex >= _renderer.clipCount) ||
            !math.all(math.isfinite(spawn.position)) || !math.all(math.isfinite(spawn.facingDir)) ||
            !math.isfinite(spawn.hp) || spawn.hp <= 0f || !math.isfinite(spawn.radius) ||
            !math.isfinite(spawn.moveSpeed) || spawn.moveSpeed < 0f ||
            !math.isfinite(spawn.scale) || !math.isfinite(spawn.animSpeed))
            return false;
        _commands.spawns.Enqueue(new SpawnCommand { spawn = spawn, request = request });
        return true;
    }

    public void QueueDespawn(EntityHandle target)
    {
        if (_commands != null)
            _commands.despawns.Enqueue(target);
    }

    public void QueueDamage(EntityHandle target, float damage)
    {
        if (_commands != null && damage > 0f && math.isfinite(damage))
            _commands.damage.Enqueue(new DamageCommand { target = target, damage = damage });
    }

    public void QueueAreaDamage(Vector2 center, ushort layer, float radius, float damage)
    {
        QueueAttack(center, center, layer, radius, damage, 0, default, false);
    }

    public void QueueChainLightning(Vector2 center, ushort layer, float radius, float damage, int hops,
        EntityHandle excluded = default)
    {
        if (hops > 0)
            QueueAttack(center, center, layer, radius, damage, hops, excluded, false);
    }

    public void QueueProjectileHit(Vector2 start, Vector2 end, ushort layer, float radius, float damage,
        EntityHandle excluded = default)
    {
        QueueAttack(start, end, layer, radius, damage, 0, excluded, true);
    }

    private void QueueAttack(Vector2 center, Vector2 end, ushort layer, float radius, float damage, int hops,
        EntityHandle excluded, bool projectile)
    {
        var position = new float2(center.x, center.y);
        var destination = new float2(end.x, end.y);
        if (!_attacks.IsCreated || !math.all(math.isfinite(position)) || !math.all(math.isfinite(destination)) ||
            !math.isfinite(radius) || radius < 0f || !math.isfinite(damage) || damage <= 0f)
            return;
        _attacks.Enqueue(new Attack
        {
            center = position,
            end = destination,
            layer = layer,
            radius = radius,
            damage = damage,
            hops = hops,
            excluded = excluded,
            projectile = projectile
        });
    }

    public bool TryFindNearestEnemy(Vector3 origin, float radius, out Vector3 position)
    {
        position = default;
        if (_world == null || _world.count == 0 || !Application.isPlaying)
            return false;

        float2 center = new float2(origin.x, origin.z);
        int2 min = _grid.GetCell(center - radius);
        int2 max = _grid.GetCell(center + radius);
        float best = radius * radius;
        int bestSlot = -1;
        int bestIndex = -1;
        for (int y = min.y; y <= max.y; y++)
        for (int x = min.x; x <= max.x; x++)
        {
            int cell = y * _grid.gridDims.x + x;
            for (int i = _grid.cellOffsets[cell]; i < _grid.cellOffsets[cell + 1]; i++)
            {
                float distance = math.distancesq(center, _grid.sortedPositions[i]);
                if (distance > best || !TryResolveGridIndex(_grid.sortedEntityIndices[i], out int index))
                    continue;
                best = distance;
                bestSlot = i;
                bestIndex = index;
            }
        }

        if (bestSlot < 0)
            return false;

        float2 point = _grid.sortedPositions[bestSlot];
        position = new Vector3(point.x, _world.positions[bestIndex].y, point.y);
        return true;
    }

    public bool TryDamageAlongSegment(Vector3 start, Vector3 end, float radius, float damage)
    {
        if (_world == null || _world.count == 0 || !Application.isPlaying)
            return false;

        int hit = SpatialQueryApi.QueryProjectileAnyLayer(_grid, new float2(start.x, start.z),
            new float2(end.x, end.z), radius);
        if (!TryResolveGridIndex(hit, out _))
            return false;

        QueueDamage(_gridHandles[hit], damage);
        return true;
    }

    private bool TryResolveGridIndex(int gridIndex, out int index)
    {
        index = -1;
        return (uint)gridIndex < (uint)_gridCount && _world.TryResolve(_gridHandles[gridIndex], out index);
    }

    public bool TryGetPosition(EntityHandle entity, out Vector3 position)
    {
        position = default;
        if (_world == null || !_world.TryResolve(entity, out int index))
            return false;
        float3 point = _world.positions[index];
        position = new Vector3(point.x, point.y, point.z);
        return true;
    }

    public bool TryGetEnemyCell(EntityHandle entity, out Vector2Int cell)
    {
        cell = default;
        if (_world == null || !_world.TryResolve(entity, out int index))
            return false;

        int key = _world.cellKeys[index];
        if (key < 0)
            return false;
        cell = new Vector2Int(key % _grid.gridDims.x, key / _grid.gridDims.x);
        return true;
    }

    public bool Teleport(EntityHandle entity, Vector3 position, ushort layer)
    {
        var point = new float3(position.x, position.y, position.z);
        if (_world == null || layer >= _nav.heights.Length || !math.all(math.isfinite(point)) ||
            !_world.TryResolve(entity, out int index))
            return false;

        int triangle = -1;
        if (_reservations.isCreated)
        {
            if (!TryFindPlacement(ref point, layer, _world.radii[index], out triangle))
                return false;
            EnsureReservations();
            if (!CanPlace(point, layer, _world.radii[index], index))
                return false;
        }

        int cell = _grid.GetCellKey(point.xz);
        if (_reservations.isCreated)
        {
            var jump = _world.layerJumps[index];
            if (jump.active)
                _reservations.RemoveLanding(index, jump);
            _reservations.Move(index, _world.cellKeys[index], cell, _world.radii[index]);
        }

        _world.positions[index] = point;
        _world.layerJumps[index] = default;
        _world.layerIds[index] = layer;
        _world.currentTriIndices[index] = triangle;
        _world.cellKeys[index] = cell;
        return true;
    }

    public bool Play(EntityHandle entity, ushort clip, float speed = 1f)
    {
        if (_world == null || !math.isfinite(speed) || (_renderer != null && clip >= _renderer.clipCount) ||
            !_world.TryResolve(entity, out int index))
            return false;

        _world.clipIndices[index] = clip;
        _world.animSpeeds[index] = speed;
        _world.stateStartTimes[index] = Time.time;
        return true;
    }

    private void LateUpdate()
    {
        _shadowMasks?.Process();
        if (_world == null)
            return;

        float time = Time.time;
        float deltaTime = Time.deltaTime;
        bool render = _renderer != null && (mainCamera || Camera.main);
        if (render)
            _renderer.Prepare(mainCamera ? mainCamera : Camera.main, time, _minShadowReceiverY);

        Vector3 point = target ? target.position + targetFootOffset : default;
        float2 targetPosition = new(point.x, point.z);
        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        var lookup = _nav.lookup.AsLookup();
        int targetTriangle = target ? FindTargetTriangle(point, lookup, triangles, vertices) : -1;
        int2 flowCell = targetTriangle >= 0
            ? (int2)math.floor((targetPosition - _grid.worldMin) / math.max(0.1f, flowRefreshCellSize)) : default;
        JobHandle flow = default;
        bool flowStale = _targetTriangle != targetTriangle ||
            (targetTriangle >= 0 && math.any(_targetFlowCell != flowCell));
        if (flowStale && (_targetTriangle == -2 || time >= _nextFlowTime))
        {
            _nextFlowTime = time + flowRefreshInterval;
            _targetTriangle = targetTriangle;
            _targetFlowCell = flowCell;
            flow = new ReverseDijkstraFlowFieldJob
            {
                triangles = triangles,
                vertices = vertices,
                heights = _nav.heights,
                integrationCosts = _costs,
                flowTargetPoints = _flowTargets,
                nextTriangles = _nextTriangles,
                heap = _heap,
                heapSlots = _heapSlots,
                targetTriangle = targetTriangle,
                targetPosition = targetPosition,
                portalMargin = portalMargin,
                layerTransitionCost = math.max(0.01f, layerTransitionCost)
            }.Schedule();
        }

        int enemyCount = _world.count;
        var positions = _world.positions.AsArray();
        var velocities = _world.velocities.AsArray();
        var facing = _world.facingDirs.AsArray();
        var enemyTriangles = _world.currentTriIndices.AsArray();
        var cells = _world.cellKeys.AsArray();
        var layers = _world.layerIds.AsArray();
        var jumps = _world.layerJumps.AsArray();
        var radii = _world.radii.AsArray();
        JobHandle grid = BuildGrid();
        var movement = new EnemyMovementAndNavJob
        {
            positions = positions,
            velocities = velocities,
            facingDirs = facing,
            currentTriIndices = enemyTriangles,
            currentCellKeys = cells,
            candidates = _moveCandidates,
            reserveMovement = _reservations.isCreated,
            layerIds = layers,
            layerJumps = jumps,
            radii = radii,
            moveSpeeds = _world.moveSpeeds.AsArray(),
            aggro = _world.aggro.AsArray(),
            aggroRangeSq = target ? aggroRange * aggroRange : -1f,
            flowTriangle = _targetTriangle,
            heights = _nav.heights,
            triangles = triangles,
            vertices = vertices,
            flowTargets = _flowTargets,
            nextTriangles = _nextTriangles,
            cellKeys = _grid.entityCellKeys,
            cellOffsets = _grid.cellOffsets,
            sortedIndices = _grid.sortedEntityIndices,
            sortedPositions = _grid.sortedPositions,
            sortedRadii = _grid.sortedRadii,
            sortedLayers = _grid.sortedLayers,
            maxRadius = _grid.maxRadius,
            lookup = lookup,
            targetPosition = targetPosition,
            targetTriangle = targetTriangle,
            gridDims = _grid.gridDims,
            worldMin = _grid.worldMin,
            cellSize = _grid.cellSize,
            deltaTime = deltaTime,
            maxNeighbors = maxNeighbors,
            separationWeight = separationWeight,
            minimumSpacing = minimumEnemySpacing,
            pushMargin = minimumEnemySpacing > 0f ? math.max(0f, enemyPushMargin) : 0f,
            maxSeparationSpeed = maxSeparationSpeed
        }.Schedule(enemyCount, 64, JobHandle.CombineDependencies(flow, grid));
        if (_reservations.isCreated && enemyCount > 0)
        {
            _movementPriority %= enemyCount;
            movement = new ReserveEnemyMovementJob
            {
                reservations = _reservations,
                positions = positions,
                velocities = velocities,
                facingDirs = facing,
                triangles = enemyTriangles,
                cellKeys = cells,
                candidates = _moveCandidates,
                radii = radii,
                layers = layers,
                jumps = jumps,
                deltaTime = deltaTime,
                worldMin = _grid.worldMin,
                cellSize = _grid.cellSize,
                gridDims = _grid.gridDims,
                first = _movementPriority++,
                rebuild = _reservationsDirty
            }.Schedule(movement);
            _reservationsDirty = false;
        }
        movement.Complete();
        aggroCount = target ? _aggroCount.Value : 0;
        _gridCount = enemyCount;
        for (int i = 0; i < enemyCount; i++)
            _gridHandles[i] = _world.GetHandle(i);

        ApplyAttacks();
        if (target)
            _enemyAttackSystem?.Tick(_world, enemyArchetypes, enemyProjectilePrefab, time, point);
        ApplyCommands(time);
        if (render && _renderer != null)
            _renderer.Render(_world, _actors, time, deltaTime);
    }

    private JobHandle BuildGrid()
    {
        var keys = new AssignCellKeysJob
        {
            positions = _world.positions.AsArray(),
            keys = _grid.entityCellKeys,
            worldMin = _grid.worldMin,
            cellSize = _grid.cellSize,
            gridDims = _grid.gridDims
        }.Schedule(_world.count, 64);
        return new BuildOffsetsAndScatterJob
        {
            positions = _world.positions.AsArray(),
            radii = _world.radii.AsArray(),
            layers = _world.layerIds.AsArray(),
            aggro = _world.aggro.AsArray(),
            aggroCount = _aggroCount,
            keys = _grid.entityCellKeys,
            counts = _grid.cellCounts,
            offsets = _grid.cellOffsets,
            cursors = _grid.writeCursors,
            indices = _grid.sortedEntityIndices,
            sortedPositions = _grid.sortedPositions,
            sortedRadii = _grid.sortedRadii,
            sortedLayers = _grid.sortedLayers,
            maxRadius = _grid.maxRadius
        }.Schedule(keys);
    }

    private void ApplyAttacks()
    {
        FixedList64Bytes<int> chain = default;
        while (_attacks.TryDequeue(out var attack))
        {
            _world.TryResolve(attack.excluded, out int excluded);
            if (attack.projectile)
            {
                int hit = SpatialQueryApi.QueryProjectile(_grid, attack.center, attack.end, attack.radius,
                    attack.layer, excluded);
                if (hit >= 0)
                    QueueDamage(_world.GetHandle(hit), attack.damage);
                continue;
            }
            if (attack.hops > 0)
            {
                SpatialQueryApi.QueryChain(_grid, attack.center, attack.radius, attack.layer, attack.hops,
                    excluded, ref chain);
                for (int i = 0; i < chain.Length; i++)
                    QueueDamage(_world.GetHandle(chain[i]), attack.damage);
                continue;
            }

            SpatialQueryApi.QueryRadius(_grid, attack.center, attack.radius, attack.layer, ref _radiusResults);
            for (int i = 0; i < _radiusResults.Length; i++)
                QueueDamage(_world.GetHandle(_radiusResults[i]), attack.damage);
        }
    }

    private void ApplyCommands(float time)
    {
        while (_commands.damage.TryDequeue(out var command))
        {
            if (!_world.TryResolve(command.target, out int index))
                continue;
            _world.hp[index] -= command.damage;
            _world.aggro[index] = 1;
            if (_world.hp[index] <= 0f)
            {
                float3 deathPoint = _world.positions[index];
                killedCount++;
                _commands.despawns.Enqueue(command.target);
                EnemyKilled?.Invoke(new Vector3(deathPoint.x, deathPoint.y, deathPoint.z));
            }
        }
        while (_commands.despawns.TryDequeue(out var entity))
        {
            _world.Despawn(entity);
            _reservationsDirty = true;
        }
        int requests = _commands.spawns.Count;
        if (requests > 0 || _waitingInitialEnemies > 0)
            EnsureReservations();
        for (int i = 0; i < requests && _commands != null && _commands.spawns.TryDequeue(out var command); i++)
        {
            var spawn = command.spawn;
            if (!TryFindPlacement(ref spawn.position, spawn.layerId, spawn.radius, out int triangle))
            {
                Spawned?.Invoke(command.request, default);
                continue;
            }

            if (_reservations.isCreated && !CanPlace(spawn.position, spawn.layerId, spawn.radius, -1))
            {
                _commands.spawns.Enqueue(command);
                continue;
            }

            EntityHandle entity = SpawnAt(spawn, triangle, time);
            Spawned?.Invoke(command.request, entity);
        }

        if (_commands != null && _waitingInitialEnemies > 0)
            AdmitWaitingEnemies(time);
    }

    private void EnsureReservations()
    {
        if (!_reservations.isCreated || !_reservationsDirty)
            return;
        _reservations.Rebuild(_world.cellKeys.AsArray(), _world.radii.AsArray(), _world.layerJumps.AsArray());
        _reservationsDirty = false;
    }

    private bool CanPlace(float3 position, ushort layer, float radius, int excluded)
    {
        return _reservations.CanReserve(position.xz, position.xz, layer, math.max(0f, radius), excluded,
            _world.positions.AsArray(), _world.layerIds.AsArray(), _world.radii.AsArray(), _world.layerJumps.AsArray());
    }

    private EntityHandle SpawnAt(EnemySpawn spawn, int triangle, float time)
    {
        var entity = _world.Spawn(spawn, time);
        if (!_world.TryResolve(entity, out int index))
            return default;

        int cell = _grid.GetCellKey(spawn.position.xz);
        _world.currentTriIndices[index] = triangle;
        _world.cellKeys[index] = cell;
        if (_reservations.isCreated)
            _reservations.Add(index, cell, _world.radii[index]);
        return entity;
    }

    private bool TryFindPlacement(ref float3 point, ushort layer, float radius, out int triangle)
    {
        float2 position = point.xz;
        var lookup = _nav.lookup.AsLookup();
        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        triangle = lookup.Find(position, layer, triangles, vertices);
        if (triangle < 0)
            triangle = lookup.FindNearest(ref position, layer, triangles, vertices, math.max(0f, radius));
        if (triangle < 0)
            return false;
        point = new float3(position.x, _nav.heights[layer], position.y);
        return true;
    }

    private void PrepareInitialSpawnPoints(TerrainNavSource source, int count)
    {
        if (count <= 0)
            return;

        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        var lookup = _nav.lookup.AsLookup();
        int targetIndex = FindTargetTriangle(target.position + targetFootOffset, lookup, triangles, vertices);
        if (targetIndex < 0)
            return;

        ushort layer = triangles[targetIndex].layerId;
        float step = math.max(minimumEnemySpacing, InitialEnemyRadius * 2f) * 1.18f;
        float rowStep = step * 0.8660254f;
        float landingClearance = math.max(minimumEnemySpacing, InitialEnemyRadius * 2f) + 0.24f;
        float landingClearanceSq = landingClearance * landingClearance;
        var layerEdges = new List<NavSegment>();
        for (int i = 0; i < triangles.Length; i++)
        {
            var triangle = triangles[i];
            if (triangle.layerId != layer)
                continue;

            for (int edge = 0; edge < 3; edge++)
            {
                int neighbor = triangle.neighbors[edge];
                if (neighbor >= 0 && triangles[neighbor].layerId != layer)
                    layerEdges.Add(new NavSegment
                    {
                        a = vertices[triangle.vertices[edge]], b = vertices[triangle.vertices[(edge + 1) % 3]]
                    });
            }
        }

        int rows = (int)math.ceil((source.max.y - source.min.y) / rowStep);
        int columns = (int)math.ceil((source.max.x - source.min.x) / step);
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            float2 position = source.min + new float2((x + (y & 1) * 0.5f) * step, y * rowStep);
            int triangle = lookup.Find(position, layer, triangles, vertices);
            if (triangle >= 0 && !IsNearLayerTransition(position, layerEdges, landingClearanceSq))
                _spawnPoints.Add(new InitialSpawnPoint
                {
                    position = new float3(position.x, _nav.heights[layer], position.y),
                    triangle = triangle
                });
        }
        ArrangeClusters(count, new float2(target.position.x, target.position.z));
    }

    private void PrepareZoneSpawnPoints(EnemySpawnZone[] zones, int limit)
    {
        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        var lookup = _nav.lookup.AsLookup();
        _spawnPoints.Clear();
        float step = math.max(minimumEnemySpacing, InitialEnemyRadius * 2f) * 1.18f;
        float rowStep = step * 0.8660254f;
        float landingClearance = math.max(minimumEnemySpacing, InitialEnemyRadius * 2f) + 0.24f;
        float landingClearanceSq = landingClearance * landingClearance;
        var edgeCache = new Dictionary<ushort, List<NavSegment>>();
        var cells = new List<InitialSpawnPoint>();
        for (int z = 0; z < zones.Length && _spawnPoints.Count < limit; z++)
        {
            var zone = zones[z];
            Vector3 world = zone.transform.position;
            ushort layer = 0;
            float bestDelta = float.MaxValue;
            bool found = false;
            float2 zoneCenter = new(world.x, world.z);
            for (int i = 0; i < _nav.heights.Length; i++)
            {
                bool covered = lookup.Find(zoneCenter, (ushort)i, triangles, vertices) >= 0;
                if (found && !covered)
                    continue;
                float delta = math.abs(_nav.heights[i] - world.y);
                if ((covered && !found) || delta < bestDelta)
                {
                    bestDelta = delta;
                    layer = (ushort)i;
                    found |= covered;
                }
            }
            if (!edgeCache.TryGetValue(layer, out var edges))
            {
                edges = BuildLayerEdges(layer, triangles, vertices);
                edgeCache[layer] = edges;
            }

            float2 center = new(world.x, world.z);
            float radiusSq = zone.radius * zone.radius;
            int rows = (int)math.ceil(zone.radius * 2f / rowStep) + 1;
            int columns = (int)math.ceil(zone.radius * 2f / step) + 1;
            cells.Clear();
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                float2 position = center - zone.radius + new float2((x + (y & 1) * 0.5f) * step, y * rowStep);
                if (math.distancesq(position, center) > radiusSq)
                    continue;
                int triangle = lookup.Find(position, layer, triangles, vertices);
                if (triangle < 0 || IsNearLayerTransition(position, edges, landingClearanceSq))
                    continue;
                cells.Add(new InitialSpawnPoint
                {
                    position = new float3(position.x, _nav.heights[layer], position.y),
                    triangle = triangle
                });
            }

            var random = new Random(zone.seed != 0 ? zone.seed : (uint)(z * 7919 + 1729));
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }

            if (cells.Count == 0)
                Debug.LogWarning($"EnemySpawnZone '{zone.name}' has no valid spawn cells on layer {layer}", zone);
            int take = math.min(math.min(zone.count, cells.Count), limit - _spawnPoints.Count);
            for (int i = 0; i < take; i++)
                _spawnPoints.Add(cells[i]);
        }

        initialEnemyTotal = _spawnPoints.Count;
        if (_reservations.isCreated)
        {
            _spawnCursor = 0;
            _waitingInitialEnemies = _spawnPoints.Count;
            return;
        }

        float time = Time.time;
        foreach (var point in _spawnPoints)
            SpawnAt(CreateInitialEnemy(point.position, triangles[point.triangle].layerId), point.triangle, time);
    }

    private List<NavSegment> BuildLayerEdges(ushort layer, NativeArray<NavTriangle> triangles,
        NativeArray<float2> vertices)
    {
        var edges = new List<NavSegment>();
        for (int i = 0; i < triangles.Length; i++)
        {
            var triangle = triangles[i];
            if (triangle.layerId != layer)
                continue;

            for (int edge = 0; edge < 3; edge++)
            {
                int neighbor = triangle.neighbors[edge];
                if (neighbor >= 0 && triangles[neighbor].layerId != layer)
                    edges.Add(new NavSegment
                    {
                        a = vertices[triangle.vertices[edge]], b = vertices[triangle.vertices[(edge + 1) % 3]]
                    });
            }
        }
        return edges;
    }

    private void ArrangeClusters(int count, float2 targetPosition)
    {
        var pool = _spawnPoints.ToArray();
        _spawnPoints.Clear();
        if (pool.Length == 0)
            return;

        int size = math.max(1, clusterSize);
        int clusters = (math.min(count, pool.Length) + size - 1) / size;
        var random = new Random(1729);
        var taken = new bool[pool.Length];
        var centers = new List<float2>(clusters);
        var best = new List<(float distance, int index)>(size + 1);
        float safeSq = clusterMinTargetDistance * clusterMinTargetDistance;
        float spacingSq = clusterSpacing * clusterSpacing;
        for (int cluster = 0; cluster < clusters; cluster++)
        {
            int center = -1;
            for (int attempt = 0; attempt < 48 && center < 0; attempt++)
            {
                int candidate = random.NextInt(pool.Length);
                if (taken[candidate])
                    continue;
                float2 point = pool[candidate].position.xz;
                if (math.distancesq(point, targetPosition) < safeSq)
                    continue;
                bool apart = true;
                foreach (var other in centers)
                    if (math.distancesq(point, other) < spacingSq)
                    {
                        apart = false;
                        break;
                    }
                if (apart)
                    center = candidate;
            }
            for (int attempt = 0; attempt < pool.Length && center < 0; attempt++)
            {
                int candidate = random.NextInt(pool.Length);
                if (!taken[candidate])
                    center = candidate;
            }
            if (center < 0)
                break;

            float2 origin = pool[center].position.xz;
            centers.Add(origin);
            best.Clear();
            for (int i = 0; i < pool.Length; i++)
            {
                if (taken[i])
                    continue;
                float distance = math.distancesq(pool[i].position.xz, origin);
                if (best.Count == size && distance >= best[best.Count - 1].distance)
                    continue;
                int slot = best.Count;
                while (slot > 0 && best[slot - 1].distance > distance)
                    slot--;
                best.Insert(slot, (distance, i));
                if (best.Count > size)
                    best.RemoveAt(best.Count - 1);
            }
            foreach (var member in best)
            {
                taken[member.index] = true;
                _spawnPoints.Add(pool[member.index]);
            }
        }

        _spawnCursor = 0;
        _waitingInitialEnemies = math.min(count, _spawnPoints.Count);
        initialEnemyTotal = _waitingInitialEnemies;
    }

    private static bool IsNearLayerTransition(float2 position, List<NavSegment> edges, float clearanceSq)
    {
        foreach (var edge in edges)
            if (math.distancesq(position, NavGeometry.Project(position, edge.a, edge.b)) < clearanceSq)
                return true;
        return false;
    }

    private void AdmitWaitingEnemies(float time)
    {
        int attempts = _initialPlacement ? _spawnPoints.Count : math.min(64, _spawnPoints.Count);
        _initialPlacement = false;
        for (int i = 0; i < attempts && _waitingInitialEnemies > 0; i++)
        {
            var point = _spawnPoints[_spawnCursor];
            _spawnCursor = (_spawnCursor + 1) % _spawnPoints.Count;
            ushort layer = _nav.triangles[point.triangle].layerId;
            if (!CanPlace(point.position, layer, InitialEnemyRadius, -1))
                continue;
            if (SpawnAt(CreateInitialEnemy(point.position, layer), point.triangle, time).version == 0)
                break;
            _waitingInitialEnemies--;
        }
    }

    private const float InitialEnemyRadius = 0.45f;

    private int _enemyCursor;
    private EnemyAttackSystem _enemyAttackSystem;

    private int NextArchetypeId()
    {
        if (enemyArchetypes == null || enemyArchetypes.Length == 0)
            return -1;
        return _enemyCursor++ / 6 % enemyArchetypes.Length;
    }

    private EnemySpawn CreateInitialEnemy(float3 position, ushort layer)
    {
        int id = NextArchetypeId();
        if (id < 0)
            return new EnemySpawn
            {
                position = position,
                layerId = layer,
                scale = initialEnemyScale,
                radius = InitialEnemyRadius,
                animSpeed = 1f,
                moveSpeed = 1.25f,
                hp = 10f,
                flags = EnemyFlags.Visible
            };
        return CreateArchetypeSpawn(id, position, layer);
    }

    private EnemySpawn CreateArchetypeSpawn(int id, float3 position, ushort layer)
    {
        var data = enemyArchetypes[id];
        ushort clip = _renderer == null || data.clipIndex < _renderer.clipCount ? data.clipIndex : (ushort)0;
        return new EnemySpawn
        {
            position = position,
            layerId = layer,
            archetypeId = (ushort)id,
            clipIndex = clip,
            scale = data.scale,
            radius = data.radius,
            animSpeed = 1f,
            moveSpeed = data.moveSpeed,
            hp = data.hp,
            flags = EnemyFlags.Visible
        };
    }

    public bool QueueArchetypeSpawn(int archetypeId, Vector3 position, int request = 0)
    {
        if (_nav == null || enemyArchetypes == null || (uint)archetypeId >= (uint)enemyArchetypes.Length)
            return false;
        ushort layer = 0;
        float best = float.MaxValue;
        for (int i = 0; i < _nav.heights.Length; i++)
        {
            float delta = math.abs(_nav.heights[i] - position.y);
            if (delta >= best)
                continue;
            best = delta;
            layer = (ushort)i;
        }
        return QueueSpawn(CreateArchetypeSpawn(archetypeId, position, layer), request);
    }

    private int FindTargetTriangle(Vector3 point, NavGridLookup lookup,
        NativeArray<NavTriangle> triangles, NativeArray<float2> vertices)
    {
        int best = -1;
        float distance = float.MaxValue;
        for (int layer = 0; layer < _nav.heights.Length; layer++)
        {
            float delta = math.abs(_nav.heights[layer] - point.y);
            if (delta >= distance)
                continue;
            int candidate = lookup.Find(new float2(point.x, point.z), (ushort)layer, triangles, vertices);
            if (candidate < 0)
                continue;
            best = candidate;
            distance = delta;
        }
        return best;
    }

    private void SpawnInitialEnemies(int count)
    {
        if (count <= 0)
            return;

        var triangles = _nav.triangles.AsArray();
        var vertices = _nav.vertices.AsArray();
        var lookup = _nav.lookup.AsLookup();
        int targetIndex = FindTargetTriangle(target.position + targetFootOffset, lookup, triangles, vertices);
        if (targetIndex < 0)
            return;
        ushort layer = triangles[targetIndex].layerId;
        var candidates = new List<int>();
        for (int i = 0; i < triangles.Length; i++)
            if (triangles[i].layerId == layer)
                candidates.Add(i);
        var random = new Random(1729);
        float time = Time.time;
        int clusterCenter = 0;
        float clusterRadius = math.sqrt(math.max(1, clusterSize)) * 0.6f;
        for (int i = 0; i < count; i++)
        {
            if (i % math.max(1, clusterSize) == 0)
                clusterCenter = candidates[random.NextInt(candidates.Count)];
            float2 around = triangles[clusterCenter].centroid + random.NextFloat2Direction() *
                random.NextFloat(0f, clusterRadius);
            int index = lookup.Find(around, layer, triangles, vertices);
            if (index < 0)
                index = clusterCenter;
            var tri = triangles[index];
            float2 weights = random.NextFloat2();
            if (math.csum(weights) > 1f)
                weights = 1f - weights;
            float2 position = math.lerp(vertices[tri.vertices.x], tri.centroid, 0.02f) * (1f - math.csum(weights)) +
                math.lerp(vertices[tri.vertices.y], tri.centroid, 0.02f) * weights.x +
                math.lerp(vertices[tri.vertices.z], tri.centroid, 0.02f) * weights.y;
            var point = new float3(position.x, _nav.heights[layer], position.y);
            SpawnAt(CreateInitialEnemy(point, layer), index, time);
        }
    }

    private void OnDestroy() => Release();

    private void Release()
    {
        _renderer?.Dispose();
        _renderer = null;
        _shadowMasks = null;
        _actors.Clear();
        _commands?.Dispose();
        _commands = null;
        _world?.Dispose();
        _world = null;
        _nav?.Dispose();
        _nav = null;
        if (_reservations.isCreated) _reservations.Dispose();
        if (_moveCandidates.IsCreated) _moveCandidates.Dispose();
        if (_grid.cellOffsets.IsCreated) _grid.Dispose();
        if (_costs.IsCreated) _costs.Dispose();
        if (_flowTargets.IsCreated) _flowTargets.Dispose();
        if (_nextTriangles.IsCreated) _nextTriangles.Dispose();
        if (_heap.IsCreated) _heap.Dispose();
        if (_heapSlots.IsCreated) _heapSlots.Dispose();
        if (_attacks.IsCreated) _attacks.Dispose();
        if (_radiusResults.IsCreated) _radiusResults.Dispose();
        if (_aggroCount.IsCreated) _aggroCount.Dispose();
        if (_gridHandles.IsCreated) _gridHandles.Dispose();
        _gridCount = 0;
        _reservationsDirty = true;
        _targetTriangle = -2;
        _navSource = null;
        _initialSpawnStarted = false;
    }
}
