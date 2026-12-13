using System;
using System.Collections.Generic;
using UnityEngine;

public class CombatProjectile : MonoBehaviour
{
    private static readonly Stack<CombatProjectile> Pool = new Stack<CombatProjectile>();
    private static readonly List<EnemyBase> QueryBuffer = new List<EnemyBase>();

    private readonly List<EnemyBase> _hitEnemies = new List<EnemyBase>();
    private CombatTeam _team;
    private Vector3 _direction;
    private float _speed;
    private float _hitRadius;
    private float _expireTime;
    private int _pierceLeft;
    private int _shotIndex;
    private float _simulationDamage;
    private Action<Vector3> _onImpact;
    private Action<EnemyBase, int> _onEnemyHit;
    private Action<PlayerManager> _onPlayerHit;
    private GameObject _prefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Pool.Clear();
        QueryBuffer.Clear();
    }

    public static CombatProjectile Spawn(ProjectileAttackData data, Vector3 position, Vector3 direction,
        CombatTeam team, int shotIndex, Action<EnemyBase, int> onEnemyHit, Action<PlayerManager> onPlayerHit,
        float simulationDamage = 0f, Action<Vector3> onImpact = null)
    {
        CombatProjectile projectile = null;
        while (Pool.Count > 0 && projectile == null)
        {
            CombatProjectile pooled = Pool.Pop();
            if (pooled != null && pooled._prefab == data.prefab) projectile = pooled;
            else if (pooled != null) Destroy(pooled.gameObject);
        }

        if (projectile == null)
        {
            GameObject go = data.prefab != null ? Instantiate(data.prefab) : new GameObject("CombatProjectile");
            projectile = go.GetComponent<CombatProjectile>();
            if (projectile == null) projectile = go.AddComponent<CombatProjectile>();
            projectile._prefab = data.prefab;
        }

        projectile._simulationDamage = simulationDamage;
        projectile._onImpact = onImpact;
        projectile.Launch(data, position, direction, team, shotIndex, onEnemyHit, onPlayerHit);
        return projectile;
    }

    private void Launch(ProjectileAttackData data, Vector3 position, Vector3 direction, CombatTeam team,
        int shotIndex, Action<EnemyBase, int> onEnemyHit, Action<PlayerManager> onPlayerHit)
    {
        _shotIndex = shotIndex;
        direction.y = 0f;
        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        _team = team;
        _speed = data.speed;
        _hitRadius = data.hitRadius;
        _pierceLeft = data.pierce;
        _expireTime = Time.time + data.lifetime;
        _onEnemyHit = onEnemyHit;
        _onPlayerHit = onPlayerHit;
        _hitEnemies.Clear();
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(_direction, Vector3.up));
        gameObject.SetActive(true);
    }

    private void Update()
    {
        Vector3 start = transform.position;
        Vector3 end = start + _direction * (_speed * Time.deltaTime);
        transform.position = end;

        bool consumed = _team == CombatTeam.Player ? HitEnemies(start, end) : HitPlayer(start, end);
        if (consumed || Time.time >= _expireTime) Release();
    }

    private bool HitEnemies(Vector3 start, Vector3 end)
    {
        Vector3 mid = (start + end) * 0.5f;
        float reach = _hitRadius + (end - start).magnitude * 0.5f + 1f;
        CombatHelper.FindEnemiesInRadius(mid, reach, QueryBuffer);

        for (int i = 0; i < QueryBuffer.Count; i++)
        {
            EnemyBase enemy = QueryBuffer[i];
            if (enemy == null || enemy.isDead || _hitEnemies.Contains(enemy)) continue;
            if (CombatAttacks.SegmentDistanceXZ(start, end, enemy.transform.position) > _hitRadius) continue;

            _hitEnemies.Add(enemy);
            _onEnemyHit?.Invoke(enemy, _shotIndex);
            _onImpact?.Invoke(end);
            if (_pierceLeft-- <= 0) return true;
        }

        GameSimulationController simulation = GameSimulationController.Active;
        if (_simulationDamage > 0f && simulation != null &&
            simulation.TryDamageAlongSegment(start, end, _hitRadius, _simulationDamage))
        {
            _onImpact?.Invoke(end);
            if (_pierceLeft-- <= 0) return true;
        }

        return false;
    }

    private bool HitPlayer(Vector3 start, Vector3 end)
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || player.isDead) return false;

        Vector3 playerPosition = player.transform.position;
        if (Mathf.Abs(playerPosition.y - end.y) > CombatAttacks.PlayerHitHeight) return false;
        if (CombatAttacks.SegmentDistanceXZ(start, end, playerPosition) > _hitRadius + CombatAttacks.PlayerHitRadius)
            return false;

        _onPlayerHit?.Invoke(player);
        return true;
    }

    private void Release()
    {
        _onEnemyHit = null;
        _onPlayerHit = null;
        _onImpact = null;
        gameObject.SetActive(false);
        Pool.Push(this);
    }
}
