using UnityEngine;

public class IGNITE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.IGNITE;

    private static readonly float[] BurnChance =
        { 0f, 0f, 0f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f, 0.45f, 1f };

    private static readonly int[] BurnDamagePerSecond =
        { 0, 0, 0, 50, 100, 150, 200, 300, 500, 550, 600, 1100 };

    private static readonly float[] BurnDurationSeconds =
        { 0f, 0f, 0f, 3f, 3f, 4f, 4f, 5f, 5f, 6f, 7f, 11f };

    private static readonly float[] BurnMoveSpeedReduction =
        { 0f, 0f, 0f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f, 0.45f, 0.7f };

    private static readonly float[] BurnDefenseReduction =
        { 0f, 0f, 0f, 0.05f, 0.05f, 0.15f, 0.15f, 0.2f, 0.2f, 0.3f, 0.3f, 0.4f };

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

        int level = Mathf.Clamp(resonanceLv, 0, BurnChance.Length - 1);
        float chance = BurnChance[level] + (Stat.Instance != null ? Stat.Instance.burnChance : 0f);
        foreach (EnemyBase enemy in enemies)
        {
            if (enemy == null) continue;

            if (chance >= 1f || Random.value < chance) ApplyBurnStats(enemy);
        }
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
    }

    public void ApplyBurnStats(EnemyBase enemy)
    {
        int level = Mathf.Clamp(resonanceLv, 3, BurnMoveSpeedReduction.Length - 1);
        if (enemy == null) return;

        float duration = BurnDurationSeconds[level];
        if (duration <= 0f)
        {
            RemoveBurnStats(enemy);
            return;
        }

        enemy.isBurning = true;
        enemy.burnEndTime = float.IsPositiveInfinity(duration) ? float.PositiveInfinity : Time.time + duration;
        enemy.burnMoveSpeedReduction = BurnMoveSpeedReduction[level];
        enemy.burnDefenseReduction = BurnDefenseReduction[level];
        enemy.burnDamagePerSecond = BurnDamagePerSecond[level];
    }

    public void RemoveBurnStats(EnemyBase enemy)
    {
        if (enemy == null) return;

        enemy.ClearBurn();
    }
}
