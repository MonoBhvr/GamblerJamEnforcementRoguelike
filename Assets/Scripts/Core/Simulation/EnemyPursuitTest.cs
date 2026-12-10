using Unity.Mathematics;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(100)]
public sealed class EnemyPursuitTest : MonoBehaviour
{
    public GameSimulationController simulation;
    public Vector3 spawnPosition = new(-10f, 1f, 0f);
    public ushort layerId;
    [Min(0.1f)] public float enemyScale = 1f;
    [Min(0f)] public float enemySpeed = 2.75f;

    private EntityHandle _enemy;
    private int _request;
    private bool _spawnPending;
    private bool _resetPending;
    private float _retryResetTime;

    private void Start()
    {
        if (!simulation)
        {
            enabled = false;
            return;
        }

        simulation.Spawned += OnSpawned;
        SpawnEnemy();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R) || (_resetPending && Time.unscaledTime >= _retryResetTime))
            ResetEnemy();
    }

    public void ResetEnemy()
    {
        if (!simulation || _spawnPending)
            return;

        bool exists = simulation.TryGetPosition(_enemy, out _);
        if (exists && !simulation.Teleport(_enemy, spawnPosition, layerId))
        {
            _resetPending = true;
            _retryResetTime = Time.unscaledTime + 0.2f;
            return;
        }

        _resetPending = false;
        if (!exists)
            SpawnEnemy();
    }

    private void SpawnEnemy()
    {
        if (_spawnPending)
            return;

        _request = GetInstanceID();
        _spawnPending = simulation.QueueSpawn(new EnemySpawn
        {
            position = new float3(spawnPosition.x, spawnPosition.y, spawnPosition.z),
            facingDir = new float2(1f, 0f),
            radius = 0.16f,
            layerId = layerId,
            scale = enemyScale,
            animSpeed = 1f,
            flags = EnemyFlags.Visible | EnemyFlags.Tint,
            moveSpeed = enemySpeed,
            hp = 10f
        }, _request);
    }

    private void OnSpawned(int request, EntityHandle enemy)
    {
        if (request != _request)
            return;
        _enemy = enemy;
        _spawnPending = false;
    }

    private void OnDestroy()
    {
        if (simulation)
            simulation.Spawned -= OnSpawned;
    }
}
