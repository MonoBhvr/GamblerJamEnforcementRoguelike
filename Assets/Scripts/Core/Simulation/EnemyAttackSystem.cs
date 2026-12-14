using Unity.Mathematics;
using UnityEngine;

internal sealed class EnemyAttackSystem
{
    private readonly float[] _ready;
    private readonly float[] _resolve;
    private readonly uint[] _owner;
    private readonly ProjectileAttackData[] _projectiles;
    private int _volley;

    public EnemyAttackSystem(int capacity, int archetypeCount)
    {
        _ready = new float[capacity];
        _resolve = new float[capacity];
        _owner = new uint[capacity];
        _projectiles = new ProjectileAttackData[archetypeCount];
    }

    public void Tick(EnemyWorld world, EnemyArchetypeData[] archetypes, GameObject projectilePrefab, float time,
        Vector3 targetPosition)
    {
        PlayerManager player = PlayerManager.Instance;
        if (world == null || archetypes == null || archetypes.Length == 0 || player == null || player.isDead)
            return;

        for (int i = 0; i < world.count; i++)
        {
            int archetypeId = world.archetypeIds[i];
            if ((uint)archetypeId >= (uint)archetypes.Length)
                continue;
            ref readonly EnemyArchetypeData data = ref archetypes[archetypeId];
            if (data.attack == EnemyAttackKind.None)
                continue;

            int id = world.denseToSparse[i];
            if ((uint)id >= (uint)_ready.Length)
                continue;

            var handle = world.GetHandle(i);
            if (_owner[id] != handle.version)
            {
                _owner[id] = handle.version;
                _ready[id] = time + UnityEngine.Random.Range(0.2f, math.max(0.3f, data.cooldown));
                _resolve[id] = -1f;
            }

            float3 position = world.positions[i];
            float dx = targetPosition.x - position.x;
            float dz = targetPosition.z - position.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            bool sameHeight = Mathf.Abs(targetPosition.y - position.y) < 2.5f;

            if (data.attack == EnemyAttackKind.Ranged)
                world.moveSpeeds[i] = distance < data.range * 0.7f ? 0f : data.moveSpeed;

            if (_resolve[id] >= 0f)
            {
                if (time < _resolve[id])
                    continue;
                _resolve[id] = -1f;
                world.flags[i] = (byte)((EnemyFlags)world.flags[i] & ~EnemyFlags.Tint);
                float reach = data.range + CombatAttacks.PlayerHitRadius + data.radius;
                if (distance <= reach * 1.15f && sameHeight)
                    player.TakeDamage(data.damage);
                _ready[id] = time + data.cooldown;
                continue;
            }

            if (time < _ready[id] || !sameHeight)
                continue;

            if (data.attack == EnemyAttackKind.Melee)
            {
                if (distance > data.range + CombatAttacks.PlayerHitRadius + data.radius)
                    continue;
                _resolve[id] = time + Mathf.Max(0.05f, data.windup);
                world.flags[i] = (byte)((EnemyFlags)world.flags[i] | EnemyFlags.Tint);
                continue;
            }

            if (distance > data.range)
                continue;
            _ready[id] = time + data.cooldown;
            Fire(archetypeId, data, projectilePrefab, new Vector3(position.x, position.y, position.z),
                new Vector3(dx, 0f, dz), player);
        }
    }

    private void Fire(int archetypeId, in EnemyArchetypeData data, GameObject prefab, Vector3 origin, Vector3 aim,
        PlayerManager player)
    {
        ProjectileAttackData projectile = _projectiles[archetypeId];
        if (projectile == null)
        {
            projectile = new ProjectileAttackData
            {
                prefab = prefab,
                pattern = data.spread >= 359f ? ProjectilePattern.Ring : ProjectilePattern.Spread,
                count = Mathf.Max(1, data.projectileCount),
                spreadAngle = data.spread,
                speed = Mathf.Max(0.5f, data.projectileSpeed),
                lifetime = data.range / Mathf.Max(0.5f, data.projectileSpeed) + 0.6f,
                hitRadius = 0.25f,
                range = data.range,
                spawnHeight = 0.4f
            };
            _projectiles[archetypeId] = projectile;
        }

        float damage = data.damage;
        CombatAttacks.FireProjectiles(projectile, 0, origin, aim, _volley++, CombatTeam.Enemy, null,
            hit => hit.TakeDamage(damage));
    }
}
