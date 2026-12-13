using System;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using Random = UnityEngine.Random;

public enum rewardType
{
    CriticalDamage,
    CriticalRate,
    PerfectCritical,
    BonusGold
}

public class CHANCE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.CHANCE;

    private static readonly float[] PassiveCriticalRateIncreasePerLevel =
        { 0f, 0f, 0f, 0.05f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.05f, 0.1f };

    private static readonly float[] LuckByLevel =
        { 0f, 0f, 0f, 0.1f, 0.15f, 0.2f, 0.3f, 0.4f, 0.5f, 0.65f, 0.8f, 2f };

    private static readonly int[] MaxRouletteGauge =
        { 0, 0, 0, 100, 95, 90, 85, 80, 70, 60, 55, 5 };

    private static readonly int[] RouletteChargePerHit =
        { 0, 0, 0, 5, 5, 5, 5, 5, 5, 5, 5, 5 };

    private static readonly float[] RouletteCriticalRateIncrease =
        { 0f, 0f, 0f, 0.2f, 0.2f, 0.25f, 0.25f, 0.3f, 0.3f, 0.35f, 0.4f, 0.5f };
    public int rouletteGage;
    public int lastLv = 0;

    private float activeRouletteCriticalRate;
    private Coroutine rouletteCriticalRateTimer;
    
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
        int level = Mathf.Clamp(resonanceLv, 0, RouletteChargePerHit.Length - 1);
        if (level < 3) return;
        int bonus = Stat.Instance != null ? Mathf.RoundToInt(Stat.Instance.rouletteChargeOnHit) : 0;
        rouletteGage += RouletteChargePerHit[level] + bonus;
        if (rouletteGage >= MaxRouletteGauge[level]) RouletteMax();
    }

    public void RouletteMax()
    {
        if (Stat.Instance == null) return;
        rouletteGage = 0;
        CombatEventBus.PublishRouletteTriggered();
        int roll = Random.Range(0, 100);
        rewardType result;
        if (roll < 30) result = rewardType.CriticalDamage;
        else if (roll < 65) result = rewardType.CriticalRate;
        else if (roll < 75) result = rewardType.PerfectCritical;
        else result = rewardType.BonusGold;

        switch (result)
        {
            case rewardType.CriticalDamage:
                Stat.Instance.DoEffect(StatType.CriticalDamage, 0.5f, 5f);
                break;
            case rewardType.CriticalRate:
                Stat stat = Stat.Instance;
                if (rouletteCriticalRateTimer != null) stat.StopCoroutine(rouletteCriticalRateTimer);

                float bonus = RouletteCriticalRateIncrease[Mathf.Clamp(resonanceLv, 0, 11)];
                stat.DoEffect(StatType.CriticalRate, bonus - activeRouletteCriticalRate, 0f);
                activeRouletteCriticalRate = bonus;
                rouletteCriticalRateTimer = stat.StartCoroutine(RemoveRouletteCriticalRate(stat));
                break;
            case rewardType.PerfectCritical:
                if (perfectCriticalTimer != null) Stat.Instance.StopCoroutine(perfectCriticalTimer);
                else Stat.Instance.OnPostProcessStat += ForceCriticalRate;
                perfectCriticalTimer = Stat.Instance.StartCoroutine(RemovePerfectCritical(Stat.Instance));
                break;
            case rewardType.BonusGold:
                Stat.Instance.AddGold(1);
                break;
        }
    }

    private Coroutine perfectCriticalTimer;

    private static float ForceCriticalRate(StatType type, float value) => type == StatType.CriticalRate ? 1f : value;

    private IEnumerator RemovePerfectCritical(Stat stat)
    {
        yield return new WaitForSeconds(3f);
        stat.OnPostProcessStat -= ForceCriticalRate;
        perfectCriticalTimer = null;
    }

    private IEnumerator RemoveRouletteCriticalRate(Stat stat)
    {
        yield return new WaitForSeconds(5f);
        stat.DoEffect(StatType.CriticalRate, -activeRouletteCriticalRate, 0f);
        activeRouletteCriticalRate = 0f;
        rouletteCriticalRateTimer = null;
    }

    public override void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        if (enemies == null || resonanceLv < 3) return;
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] == null) continue;
            OnAttackHit();
        }
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
        int maxLv = PassiveCriticalRateIncreasePerLevel.Length - 1;
        int level = Mathf.Clamp(resonanceLv, 0, maxLv);
        if (lastLv != level && Stat.Instance != null)
        {
            int previousLv = Mathf.Clamp(lastLv, 0, maxLv);
            int firstLv = Mathf.Min(previousLv, level) + 1;
            int endLv = Mathf.Max(previousLv, level);
            float direction = level > previousLv ? 1f : -1f;
            for (int lv = firstLv; lv <= endLv; lv++)
            {
                Stat.Instance.DoEffect(StatType.CriticalRate, PassiveCriticalRateIncreasePerLevel[lv] * direction, 0f);
                Stat.Instance.DoEffect(StatType.Luck, (LuckByLevel[lv] - LuckByLevel[lv - 1]) * direction, 0f);
            }
            lastLv = level;
        }
    }
}
