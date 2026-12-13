using UnityEngine;

public class VOID : Resonance
{
    protected override resonance_id DefaultId => resonance_id.VOID;

    private static readonly float[] HealthCostPerActivation =
        { 0f, 0f, 0f, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0f };

    private static readonly float[] HealthCostPerSecond =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.02f };

    private static readonly float[] AbilityCooldownSeconds =
        { 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f };

    private static readonly int[] MaxVoidStacks =
        { 0, 0, 0, 5, 6, 7, 9, 11, 13, 16, 20, int.MaxValue };

    private static readonly float[] SmallVoidSpawnChanceFromEffectTable =
        { 0f, 0f, 0f, 0.05f, 0.07f, 0.1f, 0.15f, 0.17f, 0.2f, 0.25f, 0.3f, 0.5f };

    private static readonly float[] SmallVoidPullRadius =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 2f, 2.5f, 3f, 6f };

    private static readonly float[] SmallVoidExplosionDelaySeconds =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5f, 5f, 5f, 5f };

    private static readonly int[] SmallVoidExplosionDamage =
        { 0, 0, 0, 0, 0, 0, 0, 0, 1500, 2000, 2500, 5500 };

    private int voidStacks;
    private float nextUse;
    private float nextDrain;
    private bool draining;
    public static int CurrentStacks => ResonanceManager.Instance?.GetResonance<VOID>()?.voidStacks ?? 0;

    public override void Passive()
    {
        if (!draining) return;
        if (resonanceLv != 11)
        {
            draining = false;
            return;
        }
        if (Time.time < nextDrain) return;
        nextDrain = Time.time + 1f;
        draining = SacrificeForStack(HealthCostPerSecond[11]);
    }

    public override void Active()
    {
        int level = Mathf.Clamp(resonanceLv, 0, MaxVoidStacks.Length - 1);
        if (level < 3) return;
        if (level == 11)
        {
            draining = !draining;
            if (!draining) return;
            nextDrain = Time.time + 1f;
            PublishSkillUsed();
            return;
        }
        if (voidStacks >= MaxVoidStacks[level] || Time.time < nextUse || !SacrificeForStack(HealthCostPerActivation[level])) return;
        nextUse = Time.time + AbilityCooldownSeconds[level];
        PublishSkillUsed();
    }

    private bool SacrificeForStack(float fraction)
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || Stat.Instance == null || !player.TrySacrificeHealth(player.maxHp * fraction)) return false;
        if (voidStacks < int.MaxValue) SetVoidStacks(voidStacks + 1);
        return true;
    }

    private static void PublishSkillUsed()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null) CombatEventBus.PublishVoidSkillUsed(player.transform.position);
    }

    public override void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        if (enemies == null || resonanceLv < 3) return;
        float chance = SmallVoidSpawnChanceFromEffectTable[Mathf.Min(resonanceLv, 11)];
        foreach (EnemyBase enemy in enemies)
        {
            if (enemy != null && Random.value < chance) SpawnSmallVoid(enemy.transform.position);
        }
    }

    public void SpawnSmallVoid(Vector3 position)
    {
        int level = Mathf.Clamp(resonanceLv, 0, SmallVoidPullRadius.Length - 1);
        float radius = SmallVoidPullRadius[level] > 0f ? SmallVoidPullRadius[level] : 2f;
        float delay = SmallVoidExplosionDelaySeconds[level] > 0f ? SmallVoidExplosionDelaySeconds[level] : 5f;
        float dmg = SmallVoidExplosionDamage[level] > 0 ? SmallVoidExplosionDamage[level] : 1500f;

        GameObject go = new GameObject("SmallVoidZone");
        go.transform.position = position;
        SmallVoidZone zone = go.AddComponent<SmallVoidZone>();
        zone.Initialize(radius, delay, dmg);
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
        SetVoidStacks(voidStacks);
    }

    public void SetVoidStacks(int stacks)
    {
        Stat stat = Stat.Instance;
        int level = Mathf.Clamp(resonanceLv, 0, MaxVoidStacks.Length - 1);
        stacks = Mathf.Clamp(stacks, 0, MaxVoidStacks[level]);
        if (stat == null || stacks == voidStacks) return;

        int increase = stacks - voidStacks;
        stat.DoEffect(StatType.ArmorReduction, 0.03f * increase, 0f);
        stat.DoEffect(StatType.AttackRange, 0.05f * increase, 0f);
        voidStacks = stacks;
    }
}
