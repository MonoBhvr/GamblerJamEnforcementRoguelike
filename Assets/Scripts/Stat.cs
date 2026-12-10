using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum StatType
{
    MaxHp,                  // 최대 체력
    Atk,                    // 공격력
    Def,                    // 방어력
    MovementSpeed,          // 이동 속도
    AttackSpeed,            // 공격 속도
    CriticalDamage,         // 치명타 피해
    CriticalRate,           // 치명타 확률
    AttackRange,            // 공격 사거리
    DodgeRate,              // 회피 확률

    AdditionalProjectiles,  // 추가 투사체 수
    ProjectileSpeed,        // 투사체 속도 배율
    AttackArea,             // 공격 범위 배율
    PierceCount,            // 관통 횟수
    CooldownReduction,      // 쿨타임 감소율
    StatusChance,           // 상태이상 부여 확률 배율
    StatusDuration,         // 상태이상 지속시간 배율

    HealingMultiplier,      // 체력 회복량 배율
    HealthRegeneration,     // 초당 체력 회복률
    LifeSteal,              // 흡혈률
    OverHealCap,            // 최대 보유 체력 비율

    ArmorReduction,         // 방어력 감소량
    AdditionalDamage,       // 추가 피해량
    BleedBuildup,           // 출혈 부여량 배율
    GoldGain,               // 골드 획득량 배율
    Luck,                   // 행운
    ShopPrice,              // 상점 가격 배율
    Gold,                   // 그냥 골드
    DamageDealtMultiplier,
    DamageTakenMultiplier,

    AdditionalJumps,                        // 추가 점프 횟수
    AdditionalProjectileDamageMultiplier,   // 추가 투사체 피해 배율 (Cooling Fan)

    BurnChance,                             // 화상 부여 확률 (Charcoal)
    BurnDamageMultiplier,                   // 화상 피해량 배율 (Crimson Sun)
    BurnTargetArmorReduction,               // 화상 적 방어력 감소 (Fireball)
    BurnTargetLifeSteal,                    // 화상 적 대상 추가 흡혈률 (Red Hot)
    BurnAndBleedDamageMultiplier,           // 화상+출혈 동시 적용 적 피해 배율 (Blood bones)
    BurnBasicAttackShockStack,              // 화상 적 일반 공격 시 추가 전기 스택 (Plasma)
    BleedTargetSlow,                        // 출혈 적 이동속도 감소 (Razor Blade)

    ChillSlowPerStack,                      // 냉기 스택당 이동속도 감소 (Softcream)
    FreezeDuration,                         // 빙결 지속시간 (Ice Cube)
    FreezeDotBaseDamage,                    // 빙결 적 초당 기본 피해량 (Frostbite)
    ShatterBaseDamage,                      // 기본 파쇄 피해량 (Ice slide)
    ShatterDamageMultiplier,                // 파쇄 피해량 배율 (Thermal Shock 등)

    LightningBaseDamage,                    // 기본 낙뢰 피해량 (Copper Wire)
    LightningChainRadius,                   // 낙뢰 연쇄 반경 (FLASH)
    LightningRequiredStacks,                // 낙뢰 발동 요구 스택 (Overclock: -2)
    LightningRetainStacks,                  // 낙뢰 연쇄 후 유지되는 전기 스택 (Low charge Battery)
    FrozenLightningDamageMultiplier,        // 빙결 적 대상 낙뢰 피해 배율 (Cryo Storm)

    VoidArmorReductionPerStack,             // 공허 스택당 방어력 감소 (Dark Matter)
    VoidBonusDamagePerStack,                // 공허 스택당 기본 추가 공허 피해 (Black Hole Candy)
    VoidShatterDamagePerStack,              // 공허 스택당 기본 파쇄 피해량 (Cold Star)

    NatureZoneRadius,                       // 자연 영역 초기 반경 (Watering Can)
    NatureZoneChillStackBonus,              // 자연 영역 내 냉기 부여 스택 추가 (Snowdrop)
    StardustBaseDps,                        // 별가루 기본 초당 피해량 (Stardust)
    StardustWidth,                          // 별가루 궤적 너비 (Stardust)
    StardustDuration,                       // 별가루 유지시간 (Stardust)
    StardustShockStackOnHit,                // 별가루 피해 시 전류 스택 추가 (Electric Stardust)
    StardustChillStackOnHit,                // 별가루 피해 시 냉기 스택 추가 (Snow Fairy)

    PillHealRate,                           // Pill Consumption 기본 체력 회복률 (somnifacient)
    OverdoseAttackSpeedPerStack,            // OVERDOSE 스택당 공격속도 증가량 (Wave Runner)
    RouletteChargeOnHit,                    // 적중당 룰렛 충전량
    NatureZoneMaxRadius,
    BaseBleedFraction,
    CriticalDamageTaken,
}

public class Stat : MonoBehaviour
{
    // 싱글턴
    public static Stat Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // 스탯 값들
    public float maxHp = 1000f;                 // 최대 체력 (0 ~ 999,999)
    public float atk = 1.0f;                    // 공격력 (100% 기준, 하한 0.01f)
    public float def = 1.0f;                    // 방어력 (100% 기준, 하한 0.01f)

    public float movementSpeed = 1.0f;          // 이동 속도 (100% 기준, 하한 0.1f)
    public float attackSpeed = 1.0f;            // 공격 속도 (100% 기준, 0.1f ~ 9.99f)
    public float criticalDamage = 2.0f;         // 치명타 피해 (200% 기준)
    public float criticalRate = 0.0f;           // 치명타 확률 (0% ~ 100%)
    public float attackRange = 1.0f;            // 공격 사거리 (100% 기준)
    public float dodgeRate = 0.0f;              // 회피 확률 (0% ~ 99%)

    public float additionalProjectiles = 0f;    // 추가 투사체 수
    public float projectileSpeed = 1.0f;        // 투사체 속도 배율 (100% 기준)
    public float attackArea = 1.0f;             // 공격 범위 배율 (100% 기준)
    public float pierceCount = 0f;              // 관통 횟수
    public float cooldownReduction = 0.0f;      // 쿨타임 감소율 (0% 기준)
    public float statusChance = 1.0f;           // 상태이상 부여 확률 배율 (100% 기준)
    public float statusDuration = 1.0f;         // 상태이상 지속시간 배율 (100% 기준)

    public float healingMultiplier = 1.0f;      // 체력 회복량 배율 (100% 기준)
    public float healthRegeneration = 0.01f;    // 초당 체력 회복률 (1% 기준)
    public float lifeSteal = 0.0f;              // 흡혈률 (0% 기준)
    public float overHealCap = 1.0f;            // 최대 보유 체력 비율 (100% 기준)

    public float armorReduction = 0.0f;         // 방어력 감소량 (0%p 기준)
    public float additionalDamage = 0f;         // 추가 피해량 (고정 수치)
    public float bleedBuildup = 1.0f;           // 출혈 부여량 배율 (100% 기준)
    public float goldGain = 1.0f;               // 골드 획득량 배율 (100% 기준)
    public float luck = 0.0f;                   // 행운 (0% 기준)
    public float shopPrice = 1.0f;              // 상점 가격 배율 (100% 기준)
    public int gold = 0;
    public float damageDealtMultiplier = 1f;
    public float damageTakenMultiplier = 1f;

    public float additionalJumps = 0f;
    public float additionalProjectileDamageMultiplier = 1.0f;

    public float burnChance = 0.0f;
    public float burnDamageMultiplier = 1.0f;
    public float burnTargetArmorReduction = 0.0f;
    public float burnTargetLifeSteal = 0.0f;
    public float burnAndBleedDamageMultiplier = 1.0f;
    public float burnBasicAttackShockStack = 0f;
    public float bleedTargetSlow = 0.0f;

    public float chillSlowPerStack = 0.0f;
    public float freezeDuration = 0.0f;
    public float freezeDotBaseDamage = 0f;
    public float shatterBaseDamage = 0f;
    public float shatterDamageMultiplier = 1.0f;

    public float lightningBaseDamage = 0f;
    public float lightningChainRadius = 0.0f;
    public float lightningRequiredStacks = 0f;
    public float lightningRetainStacks = 0f;
    public float frozenLightningDamageMultiplier = 1.0f;

    public float voidArmorReductionPerStack = 0.0f;
    public float voidBonusDamagePerStack = 0f;
    public float voidShatterDamagePerStack = 0f;

    public float natureZoneRadius = 0.0f;
    public float natureZoneChillStackBonus = 0f;
    public float stardustBaseDps = 0f;
    public float stardustWidth = 0.0f;
    public float stardustDuration = 0.0f;
    public float stardustShockStackOnHit = 0f;
    public float stardustChillStackOnHit = 0f;

    public float pillHealRate = 0.0f;
    public float overdoseAttackSpeedPerStack = 0.0f;
    public float rouletteChargeOnHit = 0f;
    public float natureZoneMaxRadius;
    public float baseBleedFraction;
    public float criticalDamageTaken;

    private readonly Dictionary<GameFlagType, int> _flagCounts = new Dictionary<GameFlagType, int>();
    public event Func<StatType, float, float> OnPostProcessStat;

    private bool _baseMaxHpInitialized;
    private float _baseMaxHp;

    public void InitializeBaseMaxHp(float value)
    {
        if (!_baseMaxHpInitialized)
        {
            _baseMaxHpInitialized = true;
            _baseMaxHp = maxHp;
        }

        maxHp += value - _baseMaxHp;
        _baseMaxHp = value;
    }

    public void AddFlag(GameFlagType flag)
    {
        if (_flagCounts.TryGetValue(flag, out int count)) _flagCounts[flag] = count + 1;
        else _flagCounts[flag] = 1;
    }

    public void RemoveFlag(GameFlagType flag)
    {
        if (!_flagCounts.TryGetValue(flag, out int count)) return;

        if (count <= 1) _flagCounts.Remove(flag);
        else _flagCounts[flag] = count - 1;
    }

    public bool HasFlag(GameFlagType flag)
    {
        return _flagCounts.TryGetValue(flag, out int count) && count > 0;
    }

    public void AddGold(int baseAmount)
    {
        if (baseAmount <= 0) return;

        int gained = Mathf.Max(0, Mathf.RoundToInt(baseAmount * Mathf.Max(0f, goldGain)));
        gold += gained;
        if (gained > 0) CombatEventBus.PublishGoldGained(gained);
    }

    public void DoEffect(StatType statType, float value, float sustainTime = 0)
    {
        ApplyStat(statType, value);
        if (sustainTime != 0) StartCoroutine(RemoveEffect(statType, value, sustainTime));
    }

    public void RemoveEffect(StatType statType, float value)
    {
        ApplyStat(statType, -value);
    }

    public float GetEffectiveStat(StatType statType)
    {
        float value = GetRawStat(statType);
        if (OnPostProcessStat == null) return value;

        Delegate[] handlers = OnPostProcessStat.GetInvocationList();
        for (int i = 0; i < handlers.Length; i++)
        {
            Func<StatType, float, float> fn = (Func<StatType, float, float>)handlers[i];
            value = fn(statType, value);
        }
        return value;
    }

    public float GetRawStat(StatType statType)
    {
        switch (statType)
        {
            case StatType.MaxHp: return maxHp;
            case StatType.Atk: return atk;
            case StatType.Def: return def;
            case StatType.MovementSpeed: return movementSpeed;
            case StatType.AttackSpeed: return attackSpeed;
            case StatType.CriticalDamage: return criticalDamage;
            case StatType.CriticalRate: return criticalRate;
            case StatType.AttackRange: return attackRange;
            case StatType.DodgeRate: return dodgeRate;
            case StatType.AdditionalProjectiles: return additionalProjectiles;
            case StatType.ProjectileSpeed: return projectileSpeed;
            case StatType.AttackArea: return attackArea;
            case StatType.PierceCount: return pierceCount;
            case StatType.CooldownReduction: return cooldownReduction;
            case StatType.StatusChance: return statusChance;
            case StatType.StatusDuration: return statusDuration;
            case StatType.HealingMultiplier: return healingMultiplier;
            case StatType.HealthRegeneration: return healthRegeneration;
            case StatType.LifeSteal: return lifeSteal;
            case StatType.OverHealCap: return overHealCap;
            case StatType.ArmorReduction: return armorReduction;
            case StatType.AdditionalDamage: return additionalDamage;
            case StatType.BleedBuildup: return bleedBuildup;
            case StatType.GoldGain: return goldGain;
            case StatType.Luck: return luck;
            case StatType.ShopPrice: return shopPrice;
            case StatType.Gold: return gold;
            case StatType.DamageDealtMultiplier: return damageDealtMultiplier;
            case StatType.DamageTakenMultiplier: return damageTakenMultiplier;
            case StatType.AdditionalJumps: return additionalJumps;
            case StatType.AdditionalProjectileDamageMultiplier: return additionalProjectileDamageMultiplier;
            case StatType.BurnChance: return burnChance;
            case StatType.BurnDamageMultiplier: return burnDamageMultiplier;
            case StatType.BurnTargetArmorReduction: return burnTargetArmorReduction;
            case StatType.BurnTargetLifeSteal: return burnTargetLifeSteal;
            case StatType.BurnAndBleedDamageMultiplier: return burnAndBleedDamageMultiplier;
            case StatType.BurnBasicAttackShockStack: return burnBasicAttackShockStack;
            case StatType.BleedTargetSlow: return bleedTargetSlow;
            case StatType.ChillSlowPerStack: return chillSlowPerStack;
            case StatType.FreezeDuration: return freezeDuration;
            case StatType.FreezeDotBaseDamage: return freezeDotBaseDamage;
            case StatType.ShatterBaseDamage: return shatterBaseDamage;
            case StatType.ShatterDamageMultiplier: return shatterDamageMultiplier;
            case StatType.LightningBaseDamage: return lightningBaseDamage;
            case StatType.LightningChainRadius: return lightningChainRadius;
            case StatType.LightningRequiredStacks: return lightningRequiredStacks;
            case StatType.LightningRetainStacks: return lightningRetainStacks;
            case StatType.FrozenLightningDamageMultiplier: return frozenLightningDamageMultiplier;
            case StatType.VoidArmorReductionPerStack: return voidArmorReductionPerStack;
            case StatType.VoidBonusDamagePerStack: return voidBonusDamagePerStack;
            case StatType.VoidShatterDamagePerStack: return voidShatterDamagePerStack;
            case StatType.NatureZoneRadius: return natureZoneRadius;
            case StatType.NatureZoneChillStackBonus: return natureZoneChillStackBonus;
            case StatType.StardustBaseDps: return stardustBaseDps;
            case StatType.StardustWidth: return stardustWidth;
            case StatType.StardustDuration: return stardustDuration;
            case StatType.StardustShockStackOnHit: return stardustShockStackOnHit;
            case StatType.StardustChillStackOnHit: return stardustChillStackOnHit;
            case StatType.PillHealRate: return pillHealRate;
            case StatType.OverdoseAttackSpeedPerStack: return overdoseAttackSpeedPerStack;
            case StatType.RouletteChargeOnHit: return rouletteChargeOnHit;
            case StatType.NatureZoneMaxRadius: return natureZoneMaxRadius;
            case StatType.BaseBleedFraction: return baseBleedFraction;
            case StatType.CriticalDamageTaken: return criticalDamageTaken;
            default: return 0f;
        }
    }

    public IEnumerator RemoveEffect(StatType statType, float value, float sustainTime = 0)
    {
        yield return new WaitForSeconds(sustainTime);
        ApplyStat(statType, -value);
        yield return null;
    }

    private void ApplyStat(StatType statType, float value)
    {
        switch (statType)
        {
            case StatType.MaxHp:
                maxHp += value;
                break;
            case StatType.Atk:
                atk += value;
                break;
            case StatType.Def:
                def += value;
                break;
            case StatType.MovementSpeed:
                movementSpeed += value;
                break;
            case StatType.AttackSpeed:
                attackSpeed += value;
                break;
            case StatType.CriticalDamage:
                criticalDamage += value;
                break;
            case StatType.CriticalRate:
                criticalRate += value;
                break;
            case StatType.AttackRange:
                attackRange += value;
                break;
            case StatType.DodgeRate:
                dodgeRate += value;
                break;

            case StatType.AdditionalProjectiles:
                additionalProjectiles += value;
                break;
            case StatType.ProjectileSpeed:
                projectileSpeed += value;
                break;
            case StatType.AttackArea:
                attackArea += value;
                break;
            case StatType.PierceCount:
                pierceCount += value;
                break;
            case StatType.CooldownReduction:
                cooldownReduction += value;
                break;
            case StatType.StatusChance:
                statusChance += value;
                break;
            case StatType.StatusDuration:
                statusDuration += value;
                break;

            case StatType.HealingMultiplier:
                healingMultiplier += value;
                break;
            case StatType.HealthRegeneration:
                healthRegeneration += value;
                break;
            case StatType.LifeSteal:
                lifeSteal += value;
                break;
            case StatType.OverHealCap:
                overHealCap += value;
                break;

            case StatType.ArmorReduction:
                armorReduction += value;
                break;
            case StatType.AdditionalDamage:
                additionalDamage += value;
                break;
            case StatType.BleedBuildup:
                bleedBuildup += value;
                break;
            case StatType.GoldGain:
                goldGain += value;
                break;
            case StatType.Luck:
                luck += value;
                break;
            case StatType.ShopPrice:
                shopPrice += value;
                break;
            case StatType.Gold:
                gold += (int)value;
                break;
            case StatType.DamageDealtMultiplier:
                damageDealtMultiplier += value;
                break;
            case StatType.DamageTakenMultiplier:
                damageTakenMultiplier += value;
                break;

            case StatType.AdditionalJumps:
                additionalJumps += value;
                break;
            case StatType.AdditionalProjectileDamageMultiplier:
                additionalProjectileDamageMultiplier += value;
                break;

            case StatType.BurnChance:
                burnChance += value;
                break;
            case StatType.BurnDamageMultiplier:
                burnDamageMultiplier += value;
                break;
            case StatType.BurnTargetArmorReduction:
                burnTargetArmorReduction += value;
                break;
            case StatType.BurnTargetLifeSteal:
                burnTargetLifeSteal += value;
                break;
            case StatType.BurnAndBleedDamageMultiplier:
                burnAndBleedDamageMultiplier += value;
                break;
            case StatType.BurnBasicAttackShockStack:
                burnBasicAttackShockStack += value;
                break;
            case StatType.BleedTargetSlow:
                bleedTargetSlow += value;
                break;

            case StatType.ChillSlowPerStack:
                chillSlowPerStack += value;
                break;
            case StatType.FreezeDuration:
                freezeDuration += value;
                break;
            case StatType.FreezeDotBaseDamage:
                freezeDotBaseDamage += value;
                break;
            case StatType.ShatterBaseDamage:
                shatterBaseDamage += value;
                break;
            case StatType.ShatterDamageMultiplier:
                shatterDamageMultiplier += value;
                break;

            case StatType.LightningBaseDamage:
                lightningBaseDamage += value;
                break;
            case StatType.LightningChainRadius:
                lightningChainRadius += value;
                break;
            case StatType.LightningRequiredStacks:
                lightningRequiredStacks += value;
                break;
            case StatType.LightningRetainStacks:
                lightningRetainStacks += value;
                break;
            case StatType.FrozenLightningDamageMultiplier:
                frozenLightningDamageMultiplier += value;
                break;

            case StatType.VoidArmorReductionPerStack:
                voidArmorReductionPerStack += value;
                break;
            case StatType.VoidBonusDamagePerStack:
                voidBonusDamagePerStack += value;
                break;
            case StatType.VoidShatterDamagePerStack:
                voidShatterDamagePerStack += value;
                break;

            case StatType.NatureZoneRadius:
                natureZoneRadius += value;
                break;
            case StatType.NatureZoneChillStackBonus:
                natureZoneChillStackBonus += value;
                break;
            case StatType.StardustBaseDps:
                stardustBaseDps += value;
                break;
            case StatType.StardustWidth:
                stardustWidth += value;
                break;
            case StatType.StardustDuration:
                stardustDuration += value;
                break;
            case StatType.StardustShockStackOnHit:
                stardustShockStackOnHit += value;
                break;
            case StatType.StardustChillStackOnHit:
                stardustChillStackOnHit += value;
                break;

            case StatType.PillHealRate:
                pillHealRate += value;
                break;
            case StatType.OverdoseAttackSpeedPerStack:
                overdoseAttackSpeedPerStack += value;
                break;
            case StatType.RouletteChargeOnHit:
                rouletteChargeOnHit += value;
                break;
            case StatType.NatureZoneMaxRadius:
                natureZoneMaxRadius += value;
                break;
            case StatType.BaseBleedFraction:
                baseBleedFraction += value;
                break;
            case StatType.CriticalDamageTaken:
                criticalDamageTaken += value;
                break;
        }
    }
}
