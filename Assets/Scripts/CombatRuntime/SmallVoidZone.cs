using System.Collections.Generic;
using Enforcement.BlackHole;
using UnityEngine;

public class SmallVoidZone : MonoBehaviour
{
    public float pullRadius;
    public float explosionDamage;
    public float pullSpeed = 4f;
    public float explodeTime;

    private const float VisualGrowTime = 0.4f;
    private const float SpawnRingTime = 0.5f;
    private const float ExplosionRingTime = 0.6f;

    private bool _exploded;
    private float _spawnTime;
    private float _visualRadius;
    private Transform _visual;
    private VoidBlackHole _hole;
    private readonly List<EnemyBase> _pullTargets = new List<EnemyBase>();

    public void Initialize(float radius, float delay, float damage)
    {
        pullRadius = radius;
        explosionDamage = damage;
        explodeTime = Time.time + delay;
        _spawnTime = Time.time;
        CreateVisual();
    }

    private void CreateVisual()
    {
        _visualRadius = Mathf.Clamp(pullRadius * 0.5f, 0.6f, 1.5f);
        GameObject visual = new GameObject("VoidBlackHole");
        _visual = visual.transform;
        _visual.SetParent(transform, false);
        _visual.localPosition = Vector3.up * _visualRadius;
        _visual.localScale = Vector3.zero;
        _hole = visual.AddComponent<VoidBlackHole>();
        _hole.influenceRadius = 1f;
        _hole.PlayRing(false, SpawnRingTime, 2.5f, false);
        UpdateVisualScale();
    }

    private void UpdateVisualScale()
    {
        if (_visual == null) return;

        float grow = Mathf.Clamp01((Time.time - _spawnTime) / VisualGrowTime);
        float eased = grow * grow * (3f - 2f * grow);
        _visual.localScale = Vector3.one * (_visualRadius * eased);
    }

    private void Update()
    {
        if (_exploded) return;

        UpdateVisualScale();

        CombatHelper.FindEnemiesInRadius(transform.position, pullRadius, _pullTargets);
        List<EnemyBase> targets = _pullTargets;
        for (int i = 0; i < targets.Count; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;

            Vector3 dir = transform.position - enemy.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                enemy.transform.position += dir.normalized * (pullSpeed * Time.deltaTime);
            }

            CombatEventBus.PublishVoidPullTick(new VoidPullContext
            {
                target = enemy,
                zone = this,
                deltaTime = Time.deltaTime
            });
        }

        if (Time.time >= explodeTime)
        {
            Explode();
        }
    }

    public void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        List<EnemyBase> targets = CombatHelper.FindEnemiesInRadius(transform.position, pullRadius);
        for (int i = 0; i < targets.Count; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;

            enemy.TakeDamage(new DamageContext
            {
                target = enemy,
                baseDamage = explosionDamage,
                source = DamageSource.Void,
                inVoidExplosion = true
            });
        }

        CombatEventBus.PublishVoidExplode(new VoidExplodeContext
        {
            position = transform.position,
            radius = pullRadius,
            enemies = targets.ToArray()
        });

        Stat stat = Stat.Instance;
        if (stat != null && stat.HasFlag(GameFlagType.EnableVoidStardust))
        {
            CombatHelper.SpawnStardustZone(
                transform.position,
                Mathf.Max(0.5f, stat.stardustWidth),
                stat.stardustBaseDps,
                Mathf.Max(1f, stat.stardustDuration)
            );
        }

        PlayExplosionVisual();
        Destroy(gameObject);
    }

    private void PlayExplosionVisual()
    {
        if (_visual == null || _hole == null) return;

        _visual.localScale = Vector3.one * _visualRadius;
        _visual.SetParent(null, true);
        _hole.PlayRing(true, ExplosionRingTime, Mathf.Max(1.2f, pullRadius / _visualRadius), true);
        _visual = null;
        _hole = null;
    }

    public bool Contains(Vector3 worldPos)
    {
        Vector3 delta = worldPos - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= pullRadius * pullRadius;
    }
}
