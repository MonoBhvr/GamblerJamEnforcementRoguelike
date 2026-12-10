using UnityEngine;

public class FREEZE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.FREEZE;

    private static readonly int[] ChillStacksPerHit =
        { 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 11 };

    private static readonly int[] FreezeRequiredStacks =
        { 0, 0, 0, 10, 10, 10, 10, 10, 10, 10, 10, 10 };

    private static readonly float[] FreezeDurationSeconds =
        { 0f, 0f, 0f, 2f, 2f, 3f, 3f, 4f, 4f, 5f, 6f, 10f };

    private static readonly int[] ShatterDamage =
        { 0, 0, 0, 400, 500, 600, 700, 800, 1000, 1200, 1500, 5500 };

    public override void Passive()
    {
        base.Passive();
    }

    public override void Active()
    {
        base.Active();
    }

    public override void OnAttack()
    {
        base.OnAttack();
    }

    public override void OnAttackHit()
    {
        base.OnAttackHit();
    }

    public override void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        base.OnAttackHit(enemies, isCritical);
        if (enemies == null || resonanceLv < 3) return;

        int level = Mathf.Clamp(resonanceLv, 0, ChillStacksPerHit.Length - 1);
        Stat stat = Stat.Instance;
        foreach (EnemyBase enemy in enemies)
        {
            if (enemy == null || enemy.isDead) continue;

            enemy.RefreshStatusEffects();
            if (enemy.isFrozen)
            {
                if (isCritical) Shatter(enemy);
                continue;
            }

            int stacksToAdd = ChillStacksPerHit[level];
            if (stat != null && stat.natureZoneChillStackBonus > 0f && CombatHelper.GetContainingNatureZone(enemy.transform.position) != null)
            {
                stacksToAdd += Mathf.RoundToInt(stat.natureZoneChillStackBonus);
            }
            SetChillStacks(enemy, enemy.chillStacks + stacksToAdd);
        }
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
    }

    public void AddChillStacks(EnemyBase enemy, int amount)
    {
        if (enemy == null || enemy.isDead || amount <= 0) return;

        enemy.RefreshStatusEffects();
        if (enemy.isFrozen) return;

        int stacksToAdd = amount;
        if (Stat.Instance != null && Stat.Instance.natureZoneChillStackBonus > 0f && CombatHelper.GetContainingNatureZone(enemy.transform.position) != null)
        {
            stacksToAdd += Mathf.RoundToInt(Stat.Instance.natureZoneChillStackBonus);
        }
        SetChillStacks(enemy, enemy.chillStacks + stacksToAdd);
    }

    public void Shatter(EnemyBase enemy, float extraMultiplier = 1f)
    {
        if (enemy == null || enemy.isDead || !enemy.isFrozen) return;

        int level = Mathf.Clamp(resonanceLv, 0, ShatterDamage.Length - 1);
        Stat stat = Stat.Instance;
        float baseShatter = ShatterDamage[level];
        if (stat != null)
        {
            baseShatter += stat.shatterBaseDamage + VOID.CurrentStacks * stat.voidShatterDamagePerStack;
            baseShatter *= stat.shatterDamageMultiplier;
        }
        baseShatter *= extraMultiplier;

        Vector3 pos = enemy.transform.position;
        enemy.ClearChill();

        float dealt = enemy.TakeDamage(new DamageContext
        {
            target = enemy,
            baseDamage = baseShatter,
            source = DamageSource.Shatter
        });

        CombatEventBus.PublishFreezeShatter(new ShatterContext
        {
            target = enemy,
            damage = dealt,
            position = pos
        });
    }

    public void SetChillStacks(EnemyBase enemy, int stacks)
    {
        if (enemy == null) return;
        enemy.RefreshStatusEffects();
        int level = Mathf.Clamp(resonanceLv, 0, FreezeRequiredStacks.Length - 1);
        Stat stat = Stat.Instance;
        int requiredStacks = stat != null && stat.HasFlag(GameFlagType.FreezeAtFiveChill) ? 5 : FreezeRequiredStacks[level];
        if (requiredStacks == 0) requiredStacks = stat != null && stat.HasFlag(GameFlagType.FreezeAtFiveChill) ? 5 : 10;
        if (stacks <= 0)
        {
            enemy.ClearChill();
            return;
        }
        if (enemy.isFrozen) return;

        enemy.chillStacks = stacks;
        if (stacks >= requiredStacks)
        {
            float duration = (FreezeDurationSeconds[level] > 0f ? FreezeDurationSeconds[level] : 2f) + (stat != null ? stat.freezeDuration : 0f);
            enemy.isFrozen = true;
            enemy.freezeEndTime = Time.time + duration;
            enemy.chillMoveSpeedReduction = 1f;
        }
        else
        {
            float slowPerStack = 0.05f + (stat != null ? stat.chillSlowPerStack : 0f);
            enemy.chillMoveSpeedReduction = Mathf.Clamp01(slowPerStack * stacks);
        }
    }
}
