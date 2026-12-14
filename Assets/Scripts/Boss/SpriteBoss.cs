using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BossPatternType
{
    Slam,
    Volley,
    Ring,
    Spiral,
    Charge,
    Leap,
    Summon
}

[Serializable]
public class BossPatternStep
{
    public BossPatternType type;
    [Min(0f)] public float weight = 1f;
    [Min(0)] public int minPhase;
    [Min(0f)] public float damage = 1f;
    [Min(0.5f)] public float radius = 3f;
    [Min(1)] public int count = 8;
    [Min(0.5f)] public float speed = 10f;
    [Min(0f)] public float telegraph = 0.8f;
    [Range(0f, 360f)] public float spread = 40f;
    [Min(0f)] public float distance = 8f;
    [Min(1)] public int repeats = 1;
    [Min(0f)] public float interval = 0.25f;
}

[RequireComponent(typeof(IndirectSpriteActor))]
public class SpriteBoss : BossBase
{
    private static readonly Color TelegraphColor = new Color(1f, 0.25f, 0.1f);

    [Header("Sprite Boss")]
    public GameObject projectilePrefab;
    public int minionArchetype = -1;
    [Min(0f)] public float chaseSpeed = 2f;
    [Min(0f)] public float keepDistance = 2.5f;
    [Range(0f, 1f)] public float phaseTwoHpRatio = 0.5f;
    [Min(1f)] public float phaseTwoSpeedMultiplier = 1.3f;
    public BossPatternStep[] patterns;

    private IndirectSpriteActor _actor;
    private GameSimulationController _controller;
    private bool _busy;
    private int _lastPattern = -1;
    private readonly List<int> _candidates = new List<int>();

    public int Phase => maxHp > 0f && hp <= maxHp * phaseTwoHpRatio ? 1 : 0;
    private float SpeedMultiplier => Phase > 0 ? phaseTwoSpeedMultiplier : 1f;

    protected override void OnEnable()
    {
        base.OnEnable();
        _actor = GetComponent<IndirectSpriteActor>();
        _controller = FindFirstObjectByType<GameSimulationController>();
        _busy = false;
        _lastPattern = -1;
        if (_controller != null) _controller.RegisterActor(_actor);
    }

    protected override void OnDisable()
    {
        if (_controller != null && _actor != null)
        {
            SetTelegraph(false);
            _controller.UnregisterActor(_actor);
        }
        base.OnDisable();
    }

    protected override void OnPatternStart() => _busy = true;
    protected override void OnPatternEnd() => _busy = false;
    protected override float GetPatternInterval() => patternInterval / SpeedMultiplier;

    private void LateUpdate()
    {
        if (isDead || !HasTarget || _actor == null) return;

        Vector3 toPlayer = ToPlayer;
        if (toPlayer.sqrMagnitude > 0.0001f) _actor.SetFacing(toPlayer);
        if (_busy || !canAttack || toPlayer.magnitude <= keepDistance) return;
        transform.position += CombatAttacks.Flatten(toPlayer) * (chaseSpeed * SpeedMultiplier * Time.deltaTime);
    }

    protected override IEnumerator SelectPattern()
    {
        BossPatternStep step = Pick();
        if (step == null) return null;

        switch (step.type)
        {
            case BossPatternType.Slam: return Slam(step);
            case BossPatternType.Volley: return Volley(step);
            case BossPatternType.Ring: return Volley(step);
            case BossPatternType.Spiral: return Volley(step);
            case BossPatternType.Charge: return Charge(step);
            case BossPatternType.Leap: return Leap(step);
            case BossPatternType.Summon: return Summon(step);
        }
        return null;
    }

    private BossPatternStep Pick()
    {
        if (patterns == null || patterns.Length == 0) return null;

        _candidates.Clear();
        float total = 0f;
        for (int i = 0; i < patterns.Length; i++)
        {
            if (patterns[i].minPhase > Phase || patterns[i].weight <= 0f) continue;
            if (i == _lastPattern && patterns.Length > 1) continue;
            _candidates.Add(i);
            total += patterns[i].weight;
        }
        if (_candidates.Count == 0) return null;

        float roll = UnityEngine.Random.value * total;
        int chosen = _candidates[_candidates.Count - 1];
        for (int i = 0; i < _candidates.Count; i++)
        {
            roll -= patterns[_candidates[i]].weight;
            if (roll > 0f) continue;
            chosen = _candidates[i];
            break;
        }
        _lastPattern = chosen;
        return patterns[chosen];
    }

    private void SetTelegraph(bool on)
    {
        if (_actor == null) return;
        _actor.overlayColor = TelegraphColor;
        _actor.overlayStrength = on ? 0.45f : 0f;
    }

    private IEnumerator Telegraph(float seconds)
    {
        SetTelegraph(true);
        yield return Wait(seconds / SpeedMultiplier);
        SetTelegraph(false);
    }

    private bool PlayerWithin(Vector3 center, float radius)
    {
        if (!HasTarget) return false;
        Vector3 delta = Player.transform.position - center;
        delta.y = 0f;
        return delta.magnitude <= radius + CombatAttacks.PlayerHitRadius;
    }

    private ProjectileAttackData BuildProjectile(BossPatternStep step)
    {
        bool ring = step.type != BossPatternType.Volley;
        return new ProjectileAttackData
        {
            prefab = projectilePrefab,
            pattern = ring ? ProjectilePattern.Ring : ProjectilePattern.Spread,
            count = Mathf.Max(1, step.count),
            spreadAngle = step.spread,
            spiralStep = step.type == BossPatternType.Spiral ? step.spread : 0f,
            speed = step.speed,
            lifetime = Mathf.Max(1f, step.distance / Mathf.Max(0.5f, step.speed)),
            hitRadius = 0.3f,
            range = step.distance,
            damageMultiplier = step.damage,
            spawnHeight = 0.5f
        };
    }

    private IEnumerator Slam(BossPatternStep step)
    {
        yield return WaitUntilActionable();
        yield return Telegraph(step.telegraph);
        if (PlayerWithin(transform.position, step.radius)) Player.TakeDamage(ScaleDamage(step.damage));
    }

    private IEnumerator Volley(BossPatternStep step)
    {
        ProjectileAttackData data = BuildProjectile(step);
        yield return Telegraph(step.telegraph);
        for (int i = 0; i < step.repeats; i++)
        {
            yield return WaitUntilActionable();
            if (!HasTarget) yield break;
            FireProjectiles(data, DirectionToPlayer);
            if (i < step.repeats - 1) yield return Wait(step.interval);
        }
    }

    private IEnumerator Charge(BossPatternStep step)
    {
        yield return WaitUntilActionable();
        yield return Telegraph(step.telegraph);
        if (!HasTarget) yield break;

        Vector3 direction = DirectionToPlayer;
        float duration = step.distance / Mathf.Max(0.5f, step.speed);
        float elapsed = 0f;
        bool hit = false;
        while (elapsed < duration)
        {
            yield return WaitUntilActionable();
            float dt = Mathf.Min(Time.deltaTime, duration - elapsed);
            transform.position += direction * (step.speed * dt);
            elapsed += dt;
            if (!hit && PlayerWithin(transform.position, step.radius))
            {
                hit = true;
                Player.TakeDamage(ScaleDamage(step.damage));
            }
            yield return null;
        }
    }

    private IEnumerator Leap(BossPatternStep step)
    {
        yield return WaitUntilActionable();
        yield return Telegraph(step.telegraph);
        if (!HasTarget) yield break;

        Vector3 start = transform.position;
        Vector3 end = Player.transform.position;
        end.y = start.y;
        Vector3 delta = end - start;
        if (delta.magnitude > step.distance) end = start + delta.normalized * step.distance;

        float duration = Mathf.Max(0.2f, Vector3.Distance(start, end) / Mathf.Max(0.5f, step.speed));
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return WaitUntilActionable();
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.Lerp(start, end, t);
            if (_actor != null) _actor.verticalOffset = Mathf.Sin(t * Mathf.PI) * 1.6f;
            yield return null;
        }

        if (_actor != null) _actor.verticalOffset = 0f;
        if (PlayerWithin(transform.position, step.radius)) Player.TakeDamage(ScaleDamage(step.damage));
    }

    private IEnumerator Summon(BossPatternStep step)
    {
        yield return Telegraph(step.telegraph);
        if (_controller == null || minionArchetype < 0) yield break;

        for (int i = 0; i < step.count; i++)
        {
            float angle = Mathf.PI * 2f * i / Mathf.Max(1, step.count);
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * step.radius;
            _controller.QueueArchetypeSpawn(minionArchetype, transform.position + offset);
        }
    }
}
