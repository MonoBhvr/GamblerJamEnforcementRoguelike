using UnityEngine;

public class CYBER : Resonance
{
    protected override resonance_id DefaultId => resonance_id.CYBER;

    private static readonly float[] AttackSpeedIncreasePerLevel =
        { 0f, 0f, 0f, 0.1f, 0.05f, 0.05f, 0.05f, 0.1f, 0f, 0.1f, 0f, 0.65f };

    private static readonly int[] ExtraProjectileCount =
        { 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 10 };

    private static readonly int[] TotalProjectileCount =
        { 0, 0, 0, 1, 1, 1, 1, 1, 2, 3, 4, 11 };

    private static readonly float[] ExtraProjectileDamageMultiplier =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.4f, 0.45f, 0.5f, 1f };

    private int lastLv;
    public int ProjectileCount => ExtraProjectileCount[Mathf.Clamp(resonanceLv, 0, 11)];
    public float ProjectileDamageMultiplier => ExtraProjectileDamageMultiplier[Mathf.Clamp(resonanceLv, 0, 11)];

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
        int level = Mathf.Clamp(resonanceLv, 0, AttackSpeedIncreasePerLevel.Length - 1);
        if (lastLv != level && Stat.Instance != null)
        {
            int firstLv = Mathf.Min(lastLv, level) + 1;
            int endLv = Mathf.Max(lastLv, level);
            float direction = level > lastLv ? 1f : -1f;
            for (int lv = firstLv; lv <= endLv; lv++)
            {
                Stat.Instance.DoEffect(StatType.AttackSpeed, AttackSpeedIncreasePerLevel[lv] * direction, 0f);
            }
            lastLv = level;
        }
    }
}
