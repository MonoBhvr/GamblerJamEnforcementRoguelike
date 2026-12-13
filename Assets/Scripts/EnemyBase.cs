using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum EnemyStatType
{
    MaxHp,
    Def,
}

public class EnemyBase : MonoBehaviour
{
    public static readonly List<EnemyBase> ActiveEnemies = new List<EnemyBase>();

    public float hp;
    public float maxHp;
    public bool isBoss;
    public EnemyGoldGrade goldGrade;
    public bool isDead { get; private set; }

    public int electricStacks;
    public float bleedBuildup;
    public int chillStacks { get; internal set; }
    public int shockStacks { get; internal set; }
    public int voidStacks { get; internal set; }

    public bool isBurning { get; internal set; }
    public bool isFrozen { get; internal set; }
    public bool isBleeding { get; internal set; }

    private float _baseDef = 1f;
    private float _baseMovementSpeed = 3f;
    private float _baseDamageDealtMultiplier = 1f;

    internal float burnDefenseReduction;
    internal float burnMoveSpeedReduction;
    internal float burnDamagePerSecond;
    internal float chillMoveSpeedReduction;
    internal float natureMoveSpeedReduction;
    internal float natureDamageDealtReduction;
    internal float burnEndTime;
    internal float freezeEndTime;
    internal float bleedEndTime;
    internal float bleedDamagePerSecond;
    internal StatusSource bleedSource;

    private float _nextBurnTickTime;
    private float _nextBleedTickTime;
    private float _nextFreezeDotTime;

    public float def
    {
        get
        {
            Stat stat = Stat.Instance;
            float reduction = burnDefenseReduction;
            if (stat != null)
            {
                reduction += stat.armorReduction;
                if (isBurning) reduction += stat.burnTargetArmorReduction;
                reduction += VOID.CurrentStacks * stat.voidArmorReductionPerStack;
            }
            return Mathf.Max(0.01f, _baseDef * Mathf.Max(0.01f, 1f - reduction));
        }
        set => _baseDef = value;
    }

    public float movementSpeed
    {
        get
        {
            float bleedSlow = isBleeding && Stat.Instance != null ? Stat.Instance.bleedTargetSlow : 0f;
            return Mathf.Max(0f, _baseMovementSpeed * (1f - burnMoveSpeedReduction) *
                (1f - chillMoveSpeedReduction) * (1f - natureMoveSpeedReduction) * (1f - bleedSlow));
        }
        set => _baseMovementSpeed = value;
    }

    public float damageDealtMultiplier => _baseDamageDealtMultiplier - natureDamageDealtReduction;
    public bool canAttack => !isFrozen;

    protected virtual void OnEnable()
    {
        if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
        if (maxHp <= 0f) maxHp = 1000f;
        if (hp <= 0f) hp = maxHp;
        isDead = false;
    }

    protected virtual void OnDisable()
    {
        ActiveEnemies.Remove(this);
    }

    private void Update()
    {
        if (isDead) return;

        RefreshStatusEffects();
        TickStatusDamages();
    }

    internal void RefreshStatusEffects()
    {
        if (isBurning && Time.time >= burnEndTime) ClearBurn();
        if (isFrozen && Time.time >= freezeEndTime)
        {
            FREEZE freeze = ResonanceManager.Instance?.GetResonance<FREEZE>();
            if (freeze != null) freeze.Shatter(this);
            else ClearChill();
        }
        if (isBleeding && Time.time >= bleedEndTime) ClearBleed();
    }

    private void TickStatusDamages()
    {
        if (isBurning && Time.time >= _nextBurnTickTime)
        {
            _nextBurnTickTime = Time.time + 1f;
            float dmg = TakeDamage(new DamageContext
            {
                target = this,
                baseDamage = CurrentBurnDamagePerSecond,
                source = DamageSource.Burn,
                ignoreDefense = true
            });
            CombatEventBus.PublishStatusTick(new StatusTickContext
            {
                target = this,
                damage = dmg,
                damageSource = DamageSource.Burn,
                statusSource = StatusSource.Generic
            });
        }

        if (isBleeding && Time.time >= _nextBleedTickTime)
        {
            _nextBleedTickTime = Time.time + 1f;
            float dmg = TakeDamage(new DamageContext
            {
                target = this,
                baseDamage = bleedDamagePerSecond,
                source = DamageSource.Bleed,
                statusSource = bleedSource,
                ignoreDefense = true
            });
            CombatEventBus.PublishStatusTick(new StatusTickContext
            {
                target = this,
                damage = dmg,
                damageSource = DamageSource.Bleed,
                statusSource = bleedSource
            });
        }

        if (isFrozen && Stat.Instance != null && Stat.Instance.freezeDotBaseDamage > 0f && Time.time >= _nextFreezeDotTime)
        {
            _nextFreezeDotTime = Time.time + 1f;
            TakeDamage(new DamageContext
            {
                target = this,
                baseDamage = Stat.Instance.freezeDotBaseDamage,
                source = DamageSource.Shatter,
                ignoreDefense = true
            });
        }
    }

    public void ApplyBleed(float dps, float duration, StatusSource source = StatusSource.Generic, bool scaleWithBuildup = true)
    {
        if (isDead || duration <= 0f) return;

        float buildup = scaleWithBuildup && Stat.Instance != null ? Mathf.Max(0.1f, Stat.Instance.bleedBuildup) : 1f;
        isBleeding = true;
        bleedDamagePerSecond = dps * buildup;
        bleedEndTime = Time.time + duration;
        bleedSource = source;
        if (_nextBleedTickTime <= Time.time) _nextBleedTickTime = Time.time + 1f;
    }

    public float GetRemainingBurnDamage()
    {
        if (!isBurning || burnDamagePerSecond <= 0f) return 0f;
        if (float.IsPositiveInfinity(burnEndTime)) return CurrentBurnDamagePerSecond * 10f;
        return Mathf.Max(0f, burnEndTime - Time.time) * CurrentBurnDamagePerSecond;
    }

    private float CurrentBurnDamagePerSecond =>
        burnDamagePerSecond * (Stat.Instance != null ? Mathf.Max(0f, Stat.Instance.burnDamageMultiplier) : 1f);

    public float TakeDamage(DamageContext ctx)
    {
        if (isDead || ctx == null) return 0f;
        ctx.target = this;
        CombatEventBus.PublishDamageCalculating(ctx);

        float defenseFactor = ctx.ignoreDefense ? 1f : Mathf.Max(0.01f, def);
        float finalDamage = Mathf.Max(0f, (ctx.baseDamage * ctx.multiplier) / defenseFactor);
        if (finalDamage <= 0f) return 0f;

        finalDamage = Mathf.Min(finalDamage, Mathf.Max(0f, hp));
        if (finalDamage <= 0f) return 0f;
        hp -= finalDamage;
        ResonanceManager.Instance?.GetResonance<SUBCULTURE>()?.RegisterDamage(this, finalDamage);
        CombatEventBus.PublishDamageDealt(ctx, finalDamage);

        Stat stat = Stat.Instance;
        PlayerManager player = PlayerManager.Instance;
        if (player != null && stat != null)
        {
            float totalLifeSteal = Mathf.Max(0f, stat.GetEffectiveStat(StatType.LifeSteal) + ctx.bonusLifeSteal);
            if (totalLifeSteal > 0f)
            {
                player.Heal(finalDamage * totalLifeSteal, true);
            }
        }

        if (hp <= 0f)
        {
            Die();
        }

        return finalDamage;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        hp = 0f;
        CombatEventBus.PublishEnemyKilled(this, transform.position);
        Stat.Instance?.AddGold(GoldDrop.Roll(this));
        if (!isBoss) ResonanceManager.Instance?.GetResonance<SUBCULTURE>()?.ConsumePill(this);
        gameObject.SetActive(false);
    }

    internal void ClearBurn()
    {
        isBurning = false;
        burnEndTime = 0f;
        burnMoveSpeedReduction = 0f;
        burnDefenseReduction = 0f;
        burnDamagePerSecond = 0f;
    }

    internal void ClearChill()
    {
        isFrozen = false;
        freezeEndTime = 0f;
        chillStacks = 0;
        chillMoveSpeedReduction = 0f;
    }

    internal void ClearBleed()
    {
        isBleeding = false;
        bleedEndTime = 0f;
        bleedDamagePerSecond = 0f;
        bleedSource = StatusSource.Generic;
    }

    public void DoEffect(StatType statType, float value, float sustainTime = 0f)
    {
        switch (statType)
        {
            case StatType.MaxHp:
                maxHp += value;
                break;
            case StatType.Def:
                _baseDef += value;
                break;
            case StatType.MovementSpeed:
                _baseMovementSpeed += value;
                break;
            case StatType.DamageDealtMultiplier:
                _baseDamageDealtMultiplier += value;
                break;
            default:
                return;
        }

        if (sustainTime > 0f && !float.IsPositiveInfinity(sustainTime))
        {
            StartCoroutine(RemoveEffect(statType, value, sustainTime));
        }
    }

    public IEnumerator RemoveEffect(StatType statType, float value, float sustainTime = 0f)
    {
        yield return new WaitForSeconds(sustainTime);
        DoEffect(statType, -value);
    }
}
