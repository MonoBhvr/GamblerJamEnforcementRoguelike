using System.Collections.Generic;
using UnityEngine;

public class SUBCULTURE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.SUBCULTURE;

    private static readonly float[] OverdoseCooldownAfterEndSeconds =
        { 0f, 0f, 0f, 30f, 27f, 24f, 21f, 18f, 15f, 12f, 10f, 0f };

    private static readonly float[] OverdoseDurationSeconds =
        { 0f, 0f, 0f, 6f, 7f, 8f, 9f, 10f, 11f, 13f, 15f, float.PositiveInfinity };

    private static readonly float[] OverdoseAttackPowerIncrease =
        { 0f, 0f, 0f, 0.05f, 0.075f, 0.1f, 0.125f, 0.15f, 0.175f, 0.2f, 0.25f, 0.35f };

    private static readonly float[] OverdoseAttackSpeedIncrease =
        { 0f, 0f, 0f, 0.05f, 0.075f, 0.1f, 0.125f, 0.15f, 0.175f, 0.2f, 0.25f, 0.35f };

    private static readonly float[] OverdoseHealFraction =
        { 0f, 0f, 0f, 0.05f, 0.06f, 0.07f, 0.08f, 0.09f, 0.1f, 0.12f, 0.15f, 0.25f };

    private static readonly float[] OverdoseBossDamageThreshold =
        { 0f, 0f, 0f, 0.20f, 0.20f, 0.17f, 0.17f, 0.17f, 0.10f, 0.10f, 0.10f, 0.05f };

    private int overdoseLv;
    private int overdoseStacks;
    private float overdoseEndTime;
    private float nextOverdoseTime;
    private float appliedStackAttackSpeed;
    private bool consumingPill;
    private readonly Dictionary<EnemyBase, float> bossDamage = new Dictionary<EnemyBase, float>();

    public bool isOverdoseActive => overdoseLv != 0;
    public int currentOverdoseStacks => overdoseStacks;

    public override void Passive()
    {
        base.Passive();
        Stat stat = Stat.Instance;
        if (stat == null) return;
        UpdateStackAttackSpeed(stat);
        if (overdoseLv == 0 || Time.time < overdoseEndTime) return;

        ApplyOverdoseStats(stat, overdoseLv, -1f);
        nextOverdoseTime = overdoseEndTime + OverdoseCooldownAfterEndSeconds[overdoseLv];
        overdoseLv = 0;
        bossDamage.Clear();
        CombatEventBus.PublishStateExited(PlayerStateType.Overdose);
    }

    public override void Active()
    {
        base.Active();
        Stat stat = Stat.Instance;
        int level = Mathf.Clamp(resonanceLv, 0, OverdoseDurationSeconds.Length - 1);
        if (stat == null || level < 3) return;

        Passive();
        if (overdoseLv != 0 || Time.time < nextOverdoseTime) return;

        overdoseLv = level;
        overdoseEndTime = Time.time + OverdoseDurationSeconds[level];
        ApplyOverdoseStats(stat, level, 1f);
        CombatEventBus.PublishStateEntered(PlayerStateType.Overdose);
    }

    public override void OnAttack()
    {
        base.OnAttack();
    }

    public override void OnAttackHit()
    {
        base.OnAttackHit();
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
        Stat stat = Stat.Instance;
        int level = Mathf.Clamp(resonanceLv, 0, OverdoseDurationSeconds.Length - 1);
        if (stat == null || overdoseLv == 0 || overdoseLv == level) return;

        ApplyOverdoseStats(stat, overdoseLv, -1f);
        if (level < 3)
        {
            overdoseLv = 0;
            bossDamage.Clear();
            CombatEventBus.PublishStateExited(PlayerStateType.Overdose);
            return;
        }
        if (float.IsPositiveInfinity(overdoseEndTime) || float.IsPositiveInfinity(OverdoseDurationSeconds[level]))
        {
            overdoseEndTime = Time.time + OverdoseDurationSeconds[level];
        }
        overdoseLv = level;
        ApplyOverdoseStats(stat, level, 1f);
    }

    public float AddOverdoseStack()
    {
        Passive();
        Stat stat = Stat.Instance;
        if (stat == null || overdoseLv == 0) return 0f;

        overdoseStacks++;
        stat.DoEffect(StatType.Atk, 0.02f, 0f);
        UpdateStackAttackSpeed(stat);
        CombatEventBus.PublishOverdoseStackChanged(overdoseStacks);
        return OverdoseHealFraction[overdoseLv] + 0.05f * overdoseStacks + stat.pillHealRate;
    }

    public void ConsumePill(EnemyBase target)
    {
        if (!isOverdoseActive || consumingPill) return;
        consumingPill = true;
        try
        {
        float healFraction = AddOverdoseStack();
        if (healFraction <= 0f && Stat.Instance != null)
        {
            healFraction = Stat.Instance.pillHealRate;
        }

        float healed = 0f;
        PlayerManager player = PlayerManager.Instance;
        if (player != null && healFraction > 0f)
        {
            bool allowOverheal = Stat.Instance != null && Stat.Instance.HasFlag(GameFlagType.AllowPillOverheal);
            healed = player.Heal(player.maxHp * healFraction, allowOverheal, fromPill: true);
        }

        CombatEventBus.PublishPillConsumed(new PillConsumedContext
        {
            target = target,
            healAmount = healed
        });
        }
        finally
        {
            consumingPill = false;
        }
    }

    public void RegisterDamage(EnemyBase enemy, float damage)
    {
        if (!isOverdoseActive || consumingPill || !enemy.isBoss) return;
        float threshold = enemy.maxHp * OverdoseBossDamageThreshold[overdoseLv];
        if (threshold <= 0f) return;
        bossDamage.TryGetValue(enemy, out float total);
        total += damage;
        int pills = Mathf.FloorToInt(total / threshold);
        bossDamage[enemy] = total - pills * threshold;
        for (int i = 0; i < pills; i++) ConsumePill(enemy);
    }

    private void UpdateStackAttackSpeed(Stat stat)
    {
        float target = (0.005f + stat.overdoseAttackSpeedPerStack) * overdoseStacks;
        if (target == appliedStackAttackSpeed) return;
        stat.DoEffect(StatType.AttackSpeed, target - appliedStackAttackSpeed);
        appliedStackAttackSpeed = target;
    }

    public void ClearOverdoseStacks()
    {
        Passive();
        Stat stat = Stat.Instance;
        if (stat != null)
        {
            stat.RemoveEffect(StatType.Atk, 0.02f * overdoseStacks);
            stat.RemoveEffect(StatType.AttackSpeed, appliedStackAttackSpeed);
        }
        overdoseStacks = 0;
        appliedStackAttackSpeed = 0f;
        bossDamage.Clear();
        CombatEventBus.PublishOverdoseStackChanged(0);
    }

    private void ApplyOverdoseStats(Stat stat, int level, float direction)
    {
        stat.DoEffect(StatType.Atk, OverdoseAttackPowerIncrease[level] * direction, 0f);
        stat.DoEffect(StatType.AttackSpeed, OverdoseAttackSpeedIncrease[level] * direction, 0f);
    }
}
