using System.Collections;
using UnityEngine;

public abstract class BossBase : EnemyBase
{
    [Header("Boss")]
    [Min(0f)] public float attackDamage = 100f;
    [Min(0f)] public float engageRange = 30f;
    [Min(0f)] public float patternInterval = 1.5f;

    protected int PatternCount { get; private set; }
    protected int ProjectileVolley { get; private set; }

    protected PlayerManager Player => PlayerManager.Instance;
    protected bool HasTarget => Player != null && !Player.isDead;

    protected Vector3 ToPlayer
    {
        get
        {
            if (!HasTarget) return transform.forward;
            Vector3 delta = Player.transform.position - transform.position;
            delta.y = 0f;
            return delta;
        }
    }

    protected Vector3 DirectionToPlayer => CombatAttacks.Flatten(ToPlayer);
    protected float DistanceToPlayer => ToPlayer.magnitude;

    protected override void OnEnable()
    {
        base.OnEnable();
        isBoss = true;
        PatternCount = 0;
        ProjectileVolley = 0;
        StartCoroutine(CombatRoutine());
    }

    protected abstract IEnumerator SelectPattern();

    protected virtual void OnCombatStart() { }
    protected virtual void OnPatternStart() { }
    protected virtual void OnPatternEnd() { }

    protected virtual bool CanEngage() => HasTarget && DistanceToPlayer <= engageRange;

    protected virtual float GetPatternInterval() => patternInterval;

    private IEnumerator CombatRoutine()
    {
        while (!isDead && !CanEngage()) yield return null;
        if (isDead) yield break;

        OnCombatStart();

        while (!isDead)
        {
            if (!HasTarget)
            {
                yield return null;
                continue;
            }

            IEnumerator pattern = SelectPattern();
            if (pattern == null)
            {
                yield return null;
                continue;
            }

            OnPatternStart();
            yield return pattern;
            PatternCount++;
            OnPatternEnd();

            yield return Wait(GetPatternInterval());
        }
    }

    protected IEnumerator Wait(float seconds)
    {
        float remaining = seconds;
        while (remaining > 0f)
        {
            if (canAttack) remaining -= Time.deltaTime;
            yield return null;
        }
    }

    protected IEnumerator WaitUntilActionable()
    {
        while (!canAttack) yield return null;
    }

    protected float ScaleDamage(float multiplier = 1f) => attackDamage * multiplier * damageDealtMultiplier;

    protected IEnumerator MeleeStrike(MeleeAttackData data, Vector3 forward)
    {
        yield return WaitUntilActionable();
        forward = CombatAttacks.Flatten(forward);
        Vector3 origin = transform.position;

        if (data.windup > 0f) yield return Wait(data.windup);

        PlayerManager player = Player;
        if (CombatAttacks.IsPlayerInMelee(origin, forward, data, player))
            player.TakeDamage(ScaleDamage(data.damageMultiplier));
    }

    protected IEnumerator MeleeStrikeAtPlayer(MeleeAttackData data)
    {
        return MeleeStrike(data, DirectionToPlayer);
    }

    protected void FireProjectiles(ProjectileAttackData data, Vector3 aim, int extraCount = 0)
    {
        CombatAttacks.FireProjectiles(data, extraCount, transform.position, aim, ProjectileVolley++, CombatTeam.Enemy,
            null, player => player.TakeDamage(ScaleDamage(data.damageMultiplier)));
    }

    protected IEnumerator FireVolleys(ProjectileAttackData data, int volleys, float interval, bool trackPlayer = true)
    {
        Vector3 aim = DirectionToPlayer;
        for (int i = 0; i < volleys; i++)
        {
            yield return WaitUntilActionable();
            if (trackPlayer) aim = DirectionToPlayer;
            FireProjectiles(data, aim);
            if (i < volleys - 1) yield return Wait(interval);
        }
    }

    protected IEnumerator MoveToward(Vector3 target, float speed, float stopDistance = 0.1f)
    {
        while (true)
        {
            yield return WaitUntilActionable();
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= stopDistance) yield break;
            transform.position += CombatAttacks.Flatten(delta) * (speed * Time.deltaTime);
            yield return null;
        }
    }

    protected IEnumerator Dash(Vector3 direction, float distance, float duration)
    {
        direction = CombatAttacks.Flatten(direction);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return WaitUntilActionable();
            float step = Mathf.Min(Time.deltaTime, duration - elapsed);
            transform.position += direction * (distance / duration * step);
            elapsed += step;
            yield return null;
        }
    }
}
