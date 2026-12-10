using UnityEngine;

public class VAMPIRE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.VAMPIRE;

    private static readonly float[] LifeStealIncreasePerLevel =
        { 0f, 0f, 0f, 0.05f, 0.1f, 0.15f, 0.25f, 0.35f, 0.35f, 0.35f, 0.35f, 0.55f };

    private static readonly float[] MaxHealthCapacityIncreasePerLevel =
        { 0f, 0f, 0f, 400f, 500f, 600f, 700f, 800f, 900f, 1000f, 1100f, 3300f };

    private static readonly float[] MaxOverhealFraction =
        { 0f, 0f, 0f, 0.1f, 0.15f, 0.2f, 0.3f, 0.4f, 0.5f, 0.75f, 1f, 10f };

    private int lastLv;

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

    public override void LevelEffect()
    {
        base.LevelEffect();
        int level = Mathf.Clamp(resonanceLv, 0, LifeStealIncreasePerLevel.Length - 1);
        if (lastLv != level && Stat.Instance != null)
        {
            Stat.Instance.DoEffect(StatType.LifeSteal, LifeStealIncreasePerLevel[level] - LifeStealIncreasePerLevel[lastLv]);
            Stat.Instance.DoEffect(StatType.MaxHp, MaxHealthCapacityIncreasePerLevel[level] - MaxHealthCapacityIncreasePerLevel[lastLv]);
            Stat.Instance.DoEffect(StatType.OverHealCap, MaxOverhealFraction[level] - MaxOverhealFraction[lastLv]);
            lastLv = level;
        }
    }
}
