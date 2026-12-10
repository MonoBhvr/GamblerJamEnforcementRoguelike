using UnityEngine;

public class HARDCORE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.HARDCORE;

    private static readonly float[] BerserkCooldownSeconds =
        { 0f, 0f, 0f, 25f, 22f, 19f, 16f, 13f, 10f, 8f, 6f, 0f };

    private static readonly float[] BerserkDurationSeconds =
        { 0f, 0f, 0f, 3f, 4f, 4f, 5f, 6f, 6f, 7f, 8f, float.PositiveInfinity };

    private static readonly float[] DamageDealtMultiplier =
        { 0f, 0f, 0f, 1.3f, 1.4f, 1.5f, 1.7f, 1.9f, 2f, 2.1f, 2.2f, 4f };

    private static readonly float[] DamageTakenMultiplier =
        { 0f, 0f, 0f, 1.2f, 1.3f, 1.4f, 1.5f, 1.5f, 1.6f, 1.7f, 1.8f, 2.5f };

    private static readonly float[] BleedAppliedMultiplier =
        { 0f, 0f, 0f, 1.2f, 1.4f, 1.6f, 1.9f, 2.2f, 2.5f, 2.7f, 3f, 11f };

    private static readonly float[] MoveSpeedIncrease =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.15f, 0.3f, 0.45f, 1.1f };

    private int lastLv;
    private bool hardcoreActive;
    private float hardcorePhaseStartTime;
    private float hardcoreBonusDuration;

    public bool isHardcoreActive => hardcoreActive;

    public override void Passive()
    {
        base.Passive();
        Stat stat = Stat.Instance;
        if (stat == null || lastLv < 3) return;

        if (hardcoreActive)
        {
            float endTime = hardcorePhaseStartTime + BerserkDurationSeconds[lastLv] + hardcoreBonusDuration;
            if (Time.time < endTime) return;

            ApplyHardcoreStats(stat, lastLv, -1f);
            hardcoreActive = false;
            hardcoreBonusDuration = 0f;
            hardcorePhaseStartTime = endTime;
            CombatEventBus.PublishStateExited(PlayerStateType.Hardcore);
        }
        if (Time.time < hardcorePhaseStartTime + BerserkCooldownSeconds[lastLv]) return;

        if (resonanceLv < 3)
        {
            lastLv = 0;
            return;
        }
        EnterHardcore(stat, lastLv);
    }

    public void ForceEnterHardcore()
    {
        Stat stat = Stat.Instance;
        if (stat == null || hardcoreActive) return;

        int level = Mathf.Clamp(resonanceLv, 3, BerserkCooldownSeconds.Length - 1);
        lastLv = Mathf.Max(lastLv, level);
        EnterHardcore(stat, level);
    }

    public void ExtendHardcoreDuration(float seconds)
    {
        if (!hardcoreActive || seconds <= 0f) return;

        hardcoreBonusDuration += seconds;
    }

    private void EnterHardcore(Stat stat, int level)
    {
        hardcoreActive = true;
        hardcoreBonusDuration = 0f;
        hardcorePhaseStartTime = Time.time;
        ApplyHardcoreStats(stat, level, 1f);
        CombatEventBus.PublishStateEntered(PlayerStateType.Hardcore);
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

    public override void LevelEffect()
    {
        base.LevelEffect();
        Stat stat = Stat.Instance;
        int level = Mathf.Clamp(resonanceLv, 0, BerserkCooldownSeconds.Length - 1);
        if (lastLv == level || stat == null || (level < 3 && hardcoreActive)) return;

        if (hardcoreActive)
        {
            ApplyHardcoreStats(stat, lastLv, -1f);
            hardcoreActive = level >= 3;
            if (hardcoreActive) ApplyHardcoreStats(stat, level, 1f);
        }
        if (lastLv < 3) hardcorePhaseStartTime = Time.time;
        lastLv = level;
    }

    private void ApplyHardcoreStats(Stat stat, int level, float direction)
    {
        stat.DoEffect(StatType.DamageDealtMultiplier, (DamageDealtMultiplier[level] - 1f) * direction, 0f);
        stat.DoEffect(StatType.DamageTakenMultiplier, (DamageTakenMultiplier[level] - 1f) * direction, 0f);
        stat.DoEffect(StatType.BleedBuildup, (BleedAppliedMultiplier[level] - 1f) * direction, 0f);
        stat.DoEffect(StatType.BaseBleedFraction, 0.1f * direction);
        stat.DoEffect(StatType.MovementSpeed, MoveSpeedIncrease[level] * direction, 0f);
    }
}
