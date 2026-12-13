using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class FourLeafCloverEffect : ConditionalStatEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem) =>
        new Runtime(inventory, ownerItem, base.CreateRuntime(inventory, ownerItem));

    private sealed class Runtime : ItemEffectRuntime
    {
        private readonly ItemEffectRuntime luck;

        public Runtime(ItemInventory inventory, ItemSO item, ItemEffectRuntime luck) : base(inventory, item)
        {
            this.luck = luck;
        }

        public override void OnEquip()
        {
            luck.OnEquip();
            Stat.Instance?.DoEffect(StatType.NatureZoneMaxRadius, 1f);
            CombatEventBus.OnRouletteTriggered += ExpandZone;
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnRouletteTriggered -= ExpandZone;
            Stat.Instance?.RemoveEffect(StatType.NatureZoneMaxRadius, 1f);
            luck.OnUnequip();
        }

        private static void ExpandZone()
        {
            PlayerManager player = PlayerManager.Instance;
            if (player != null) CombatHelper.GetContainingNatureZone(player.transform.position)?.Expand(0.5f);
        }
    }
}

[Serializable]
public class RedShiftEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem) => new Runtime(inventory, ownerItem);

    private sealed class Runtime : ItemEffectRuntime
    {
        private float bonus;
        private float expiresAt;

        public Runtime(ItemInventory inventory, ItemSO item) : base(inventory, item) { }

        public override void OnEquip() => CombatEventBus.OnDash += ApplyBoost;

        public override void OnTick(float dt)
        {
            if (bonus > 0f && Time.time >= expiresAt) ClearBoost();
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnDash -= ApplyBoost;
            ClearBoost();
        }

        private void ApplyBoost()
        {
            ClearBoost();
            bonus = ResonanceManager.Instance?.GetResonance<HARDCORE>()?.isHardcoreActive == true ? 0.6f : 0.3f;
            expiresAt = Time.time + 0.5f;
            Stat.Instance?.DoEffect(StatType.AttackSpeed, bonus);
        }

        private void ClearBoost()
        {
            Stat.Instance?.RemoveEffect(StatType.AttackSpeed, bonus);
            bonus = 0f;
        }
    }
}

[Serializable]
public class BlackSocketEffect : ItemEffect
{
    public override void OnEquip()
    {
        if (Stat.Instance != null) Stat.Instance.OnPostProcessStat += AddProjectileDamage;
    }

    public override void OnUnequip()
    {
        if (Stat.Instance != null) Stat.Instance.OnPostProcessStat -= AddProjectileDamage;
    }

    private static float AddProjectileDamage(StatType stat, float value) =>
        stat == StatType.AdditionalProjectileDamageMultiplier ? value + 0.01f * VOID.CurrentStacks : value;
}

[Serializable]
public class ElectricFuneralEffect : ItemEffect
{
    public override void OnEquip()
    {
        CombatEventBus.OnDamageCalculating += BoostLightning;
        CombatEventBus.OnLightningHit += ApplyBleed;
    }

    public override void OnUnequip()
    {
        CombatEventBus.OnDamageCalculating -= BoostLightning;
        CombatEventBus.OnLightningHit -= ApplyBleed;
    }

    private static void BoostLightning(DamageContext ctx)
    {
        ResonanceManager manager = ResonanceManager.Instance;
        if (ctx.source == DamageSource.Lightning && manager?.GetResonance<SUBCULTURE>()?.isOverdoseActive == true
            && manager.GetResonance<HARDCORE>()?.isHardcoreActive == true) ctx.multiplier *= 1.5f;
    }

    private static void ApplyBleed(LightningHitContext ctx)
    {
        if (ctx.damage > 0f && ctx.target != null)
            ctx.target.ApplyBleed(ctx.damage * 0.3f, 1f, scaleWithBuildup: false);
    }
}

[Serializable]
public class GardenOfEdenEffect : ItemEffect
{
    public override void OnEquip()
    {
        if (Stat.Instance != null) Stat.Instance.OnPostProcessStat += AddOverhealCapacity;
        CombatEventBus.OnHealthSacrificed += RestoreHealth;
    }

    public override void OnUnequip()
    {
        if (Stat.Instance != null) Stat.Instance.OnPostProcessStat -= AddOverhealCapacity;
        CombatEventBus.OnHealthSacrificed -= RestoreHealth;
    }

    private static float AddOverhealCapacity(StatType stat, float value) =>
        stat == StatType.OverHealCap ? value + 0.02f * VOID.CurrentStacks : value;

    private static void RestoreHealth(float amount)
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null && CombatHelper.GetContainingNatureZone(player.transform.position) != null)
            player.Heal(amount * 0.3f, true);
    }
}

[Serializable]
public class ArtificialAngelEffect : ItemEffect
{
    public override void OnEquip() => CombatEventBus.OnDodge += LaunchProjectiles;
    public override void OnUnequip() => CombatEventBus.OnDodge -= LaunchProjectiles;

    private static void LaunchProjectiles()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null) return;
        Vector3 origin = player.transform.position;
        List<EnemyBase> enemies = CombatHelper.FindEnemiesInRadius(origin, 10f);
        if (enemies.Count == 0) return;
        enemies.Sort((left, right) => (left.transform.position - origin).sqrMagnitude.CompareTo((right.transform.position - origin).sqrMagnitude));
        for (int i = 0; i < 5; i++)
        {
            GameObject projectile = new GameObject("Artificial Angel Projectile");
            projectile.transform.position = origin;
            projectile.AddComponent<ArtificialAngelProjectile>().Initialize(enemies[i % enemies.Count], player);
        }
    }
}

[Serializable]
public class FiveStarEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnDodge += HandleDodge;
        public override void OnUnequip() => CombatEventBus.OnDodge -= HandleDodge;

        private void HandleDodge()
        {
            if (BuffController.Instance == null) return;

            BuffController.Instance.AddBuff("FiveStar", StatType.CriticalDamage, 0.15f, 10f, 5, false);
        }
    }
}

[Serializable]
public class ThermalShockEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnStatusTick += HandleStatusTick;
        public override void OnUnequip() => CombatEventBus.OnStatusTick -= HandleStatusTick;

        private void HandleStatusTick(StatusTickContext ctx)
        {
            if (ctx == null || ctx.damageSource != DamageSource.Burn || ctx.target == null || !ctx.target.isFrozen) return;

            FREEZE freeze = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<FREEZE>() : null;
            if (freeze != null) freeze.Shatter(ctx.target, 2f);
        }
    }
}

[Serializable]
public class CrimsonSunEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private float _appliedBonus;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            if (PlayerManager.Instance != null)
            {
                PlayerManager.Instance.OnOverHealRatioChanged += HandleOverHealChanged;
                HandleOverHealChanged(PlayerManager.Instance.overHealRatio);
            }
        }

        public override void OnUnequip()
        {
            if (PlayerManager.Instance != null)
            {
                PlayerManager.Instance.OnOverHealRatioChanged -= HandleOverHealChanged;
            }
            if (_appliedBonus != 0f && Stat.Instance != null)
            {
                Stat.Instance.RemoveEffect(StatType.BurnDamageMultiplier, _appliedBonus);
                _appliedBonus = 0f;
            }
        }

        private void HandleOverHealChanged(float ratio)
        {
            if (Stat.Instance == null) return;

            float targetBonus = ratio * 0.5f;
            float delta = targetBonus - _appliedBonus;
            if (Mathf.Approximately(delta, 0f)) return;

            Stat.Instance.DoEffect(StatType.BurnDamageMultiplier, delta, 0f);
            _appliedBonus = targetBonus;
        }
    }
}

[Serializable]
public class DinnerEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private bool _applied;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnStateEntered += HandleStateChanged;
            CombatEventBus.OnStateExited += HandleStateChanged;
            CombatEventBus.OnPillConsumed += HandlePillConsumed;
            RefreshBothActive();
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnStateEntered -= HandleStateChanged;
            CombatEventBus.OnStateExited -= HandleStateChanged;
            CombatEventBus.OnPillConsumed -= HandlePillConsumed;
            RemoveBuff();
        }

        private void HandleStateChanged(PlayerStateType state)
        {
            if (state == PlayerStateType.Overdose || state == PlayerStateType.Hardcore)
            {
                RefreshBothActive();
            }
        }

        private void RefreshBothActive()
        {
            if (ResonanceManager.Instance == null) return;

            SUBCULTURE sub = ResonanceManager.Instance.GetResonance<SUBCULTURE>();
            HARDCORE hc = ResonanceManager.Instance.GetResonance<HARDCORE>();
            bool bothActive = sub != null && sub.isOverdoseActive && hc != null && hc.isHardcoreActive;

            if (bothActive && !_applied && Stat.Instance != null)
            {
                Stat.Instance.DoEffect(StatType.Atk, 0.2f, 0f);
                Stat.Instance.DoEffect(StatType.AttackSpeed, 0.2f, 0f);
                _applied = true;
            }
            else if (!bothActive && _applied)
            {
                RemoveBuff();
            }
        }

        private void RemoveBuff()
        {
            if (!_applied || Stat.Instance == null) return;

            Stat.Instance.RemoveEffect(StatType.Atk, 0.2f);
            Stat.Instance.RemoveEffect(StatType.AttackSpeed, 0.2f);
            _applied = false;
        }

        private void HandlePillConsumed(PillConsumedContext ctx)
        {
            if (ctx == null || ctx.target == null || !ctx.target.isBoss || ctx.target.isDead) return;

            float atk = Stat.Instance != null ? Stat.Instance.GetEffectiveStat(StatType.Atk) : 1f;
            ctx.target.TakeDamage(new DamageContext
            {
                target = ctx.target,
                baseDamage = 500f * atk,
                source = DamageSource.Pill
            });
        }
    }
}

[Serializable]
public class GrotesqueEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnVoidSkillUsed += HandleVoidSkillUsed;
            CombatEventBus.OnDamageDealt += HandleDamageDealt;
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnVoidSkillUsed -= HandleVoidSkillUsed;
            CombatEventBus.OnDamageDealt -= HandleDamageDealt;
        }

        private void HandleVoidSkillUsed(Vector3 position)
        {
            List<EnemyBase> targets = CombatHelper.FindEnemiesInRadius(position, 10f);
            for (int i = 0; i < targets.Count; i++)
            {
                CombatHelper.ApplyBleed(targets[i], 100f, 5f, StatusSource.GrotesqueBlood);
            }
        }

        private void HandleDamageDealt(DamageContext ctx, float finalDamage)
        {
            if (ctx == null || ctx.source != DamageSource.Bleed || ctx.statusSource != StatusSource.GrotesqueBlood) return;

            if (PlayerManager.Instance != null && finalDamage > 0f)
            {
                PlayerManager.Instance.Heal(finalDamage * 0.3f, false);
            }
        }
    }
}

[Serializable]
public class GoldProcessorEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private int _accumulatedGold;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnGoldGained += HandleGoldGained;
        public override void OnUnequip() => CombatEventBus.OnGoldGained -= HandleGoldGained;

        private void HandleGoldGained(int amount)
        {
            if (amount <= 0 || BuffController.Instance == null) return;

            _accumulatedGold += amount;
            while (_accumulatedGold >= 10)
            {
                _accumulatedGold -= 10;
                BuffController.Instance.AddBuff("GoldProcessor_CD", StatType.CriticalDamage, 0.02f, 20f);
                BuffController.Instance.AddBuff("GoldProcessor_CR", StatType.CriticalRate, 0.02f, 20f);
            }
        }
    }
}

[Serializable]
public class SanguineBlossomEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private float _timer;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnTick(float dt)
        {
            if (NatureZone.ActiveZones.Count == 0) return;

            _timer += dt;
            if (_timer < 15f) return;
            _timer -= 15f;

            NatureZone zone = NatureZone.ActiveZones[UnityEngine.Random.Range(0, NatureZone.ActiveZones.Count)];
            if (zone == null) return;

            CombatHelper.SpawnSanguineBlossom(zone.GetRandomPointInside());
        }
    }
}

[Serializable]
public class HellsGateEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnVoidExplode += HandleVoidExplode;
        public override void OnUnequip() => CombatEventBus.OnVoidExplode -= HandleVoidExplode;

        private void HandleVoidExplode(VoidExplodeContext ctx)
        {
            if (ctx == null || ctx.enemies == null) return;

            IGNITE ignite = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<IGNITE>() : null;
            for (int i = 0; i < ctx.enemies.Length; i++)
            {
                EnemyBase enemy = ctx.enemies[i];
                if (enemy == null || enemy.isDead || !enemy.isBurning) continue;

                float remaining = enemy.GetRemainingBurnDamage();
                if (remaining > 0f)
                {
                    enemy.TakeDamage(new DamageContext
                    {
                        target = enemy,
                        baseDamage = remaining * 1.5f,
                        source = DamageSource.Void
                    });
                }

                if (!enemy.isDead && ignite != null) ignite.ApplyBurnStats(enemy);
            }
        }
    }
}

[Serializable]
public class PlatinumDiscoEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnPillConsumed += HandlePillConsumed;
        public override void OnUnequip() => CombatEventBus.OnPillConsumed -= HandlePillConsumed;

        private void HandlePillConsumed(PillConsumedContext ctx)
        {
            SHOCK shock = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SHOCK>() : null;
            if (shock == null) return;

            Vector3 pos = ctx != null && ctx.target != null
                ? ctx.target.transform.position
                : (PlayerManager.Instance != null ? PlayerManager.Instance.transform.position : Vector3.zero);
            shock.TriggerLightningAt(pos, true, ctx != null ? ctx.target : null);
        }
    }
}

[Serializable]
public class EventHorizonEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private readonly Dictionary<EnemyBase, float> _pullAccumulators = new Dictionary<EnemyBase, float>();

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnVoidPullTick += HandleVoidPullTick;
            CombatEventBus.OnDamageCalculating += HandleDamageCalculating;
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnVoidPullTick -= HandleVoidPullTick;
            CombatEventBus.OnDamageCalculating -= HandleDamageCalculating;
            _pullAccumulators.Clear();
        }

        private void HandleVoidPullTick(VoidPullContext ctx)
        {
            if (ctx == null || ctx.target == null || ctx.target.isDead) return;

            SHOCK shock = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SHOCK>() : null;
            if (shock == null) return;

            _pullAccumulators.TryGetValue(ctx.target, out float acc);
            acc += ctx.deltaTime * 3f;
            int stacks = Mathf.FloorToInt(acc);
            if (stacks > 0)
            {
                acc -= stacks;
                shock.AddShockStacks(ctx.target, stacks);
            }
            _pullAccumulators[ctx.target] = acc;
        }

        private void HandleDamageCalculating(DamageContext ctx)
        {
            if (ctx == null || ctx.source != DamageSource.Lightning || ctx.target == null) return;

            SmallVoidZone[] zones = UnityEngine.Object.FindObjectsByType<SmallVoidZone>(FindObjectsSortMode.None);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null && zones[i].Contains(ctx.target.transform.position))
                {
                    ctx.multiplier *= 2f;
                    return;
                }
            }
        }
    }
}

[Serializable]
public class DanceOfDeathEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private int _stacks;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnDodge += HandleDodge;
            CombatEventBus.OnStateExited += HandleStateExited;
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnDodge -= HandleDodge;
            CombatEventBus.OnStateExited -= HandleStateExited;
            ClearStacks();
        }

        private void HandleDodge()
        {
            HARDCORE hc = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<HARDCORE>() : null;
            if (hc == null || !hc.isHardcoreActive || Stat.Instance == null) return;

            _stacks++;
            Stat.Instance.DoEffect(StatType.DamageDealtMultiplier, 0.1f, 0f);
            hc.ExtendHardcoreDuration(1f);
        }

        private void HandleStateExited(PlayerStateType state)
        {
            if (state == PlayerStateType.Hardcore) ClearStacks();
        }

        private void ClearStacks()
        {
            if (_stacks <= 0 || Stat.Instance == null)
            {
                _stacks = 0;
                return;
            }

            Stat.Instance.RemoveEffect(StatType.DamageDealtMultiplier, 0.1f * _stacks);
            _stacks = 0;
        }
    }
}

[Serializable]
public class WildfireEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip() => CombatEventBus.OnEnemyKilled += HandleEnemyKilled;
        public override void OnUnequip() => CombatEventBus.OnEnemyKilled -= HandleEnemyKilled;

        private void HandleEnemyKilled(EnemyBase enemy, Vector3 position)
        {
            if (enemy == null || !enemy.isBurning) return;

            NatureZone zone = CombatHelper.GetContainingNatureZone(position);
            if (zone == null) return;

            zone.Expand(-0.2f);
            IGNITE ignite = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<IGNITE>() : null;
            if (ignite == null) return;

            List<EnemyBase> inside = zone.GetEnemiesInside();
            for (int i = 0; i < inside.Count; i++)
            {
                ignite.ApplyBurnStats(inside[i]);
            }
        }
    }
}

[Serializable]
public class EndlessEightEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            if (Stat.Instance != null) Stat.Instance.OnPostProcessStat += HandlePostProcess;
        }

        public override void OnUnequip()
        {
            if (Stat.Instance != null) Stat.Instance.OnPostProcessStat -= HandlePostProcess;
        }

        private float HandlePostProcess(StatType statType, float value)
        {
            switch (statType)
            {
                case StatType.CriticalDamage:
                case StatType.Atk:
                case StatType.Def:
                case StatType.AttackSpeed:
                case StatType.MovementSpeed:
                case StatType.LifeSteal:
                    if (Mathf.RoundToInt(value * 100f) == 88) return value + 8f;
                    return value;
                default:
                    return value;
            }
        }
    }
}

[Serializable]
public class MakeAWishEffect : ItemEffect
{
    public ItemSO replacementItem;

    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem, replacementItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private readonly ItemSO _replacement;

        public Runtime(ItemInventory inventory, ItemSO ownerItem, ItemSO replacement) : base(inventory, ownerItem)
        {
            _replacement = replacement;
        }

        public override void OnEquip() => CombatEventBus.OnBeforeDeath += HandleBeforeDeath;
        public override void OnUnequip() => CombatEventBus.OnBeforeDeath -= HandleBeforeDeath;

        private void HandleBeforeDeath(DeathContext ctx)
        {
            if (ctx == null || ctx.isPrevented) return;

            ctx.PreventDeath(1f);
            if (Inventory != null) Inventory.ReplaceItem(OwnerItem, _replacement);
        }
    }
}

[Serializable]
public class VirtualInsanityEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private int _appliedStacks;

        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnStateEntered += HandleStateEntered;
            CombatEventBus.OnOverdoseStackChanged += HandleOverdoseStackChanged;

            SUBCULTURE sub = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SUBCULTURE>() : null;
            if (sub != null)
            {
                if (sub.isOverdoseActive) EnterHardcore();
                HandleOverdoseStackChanged(sub.currentOverdoseStacks);
            }
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnStateEntered -= HandleStateEntered;
            CombatEventBus.OnOverdoseStackChanged -= HandleOverdoseStackChanged;
            HandleOverdoseStackChanged(0);
        }

        private void HandleStateEntered(PlayerStateType state)
        {
            if (state == PlayerStateType.Overdose) EnterHardcore();
        }

        private void EnterHardcore()
        {
            HARDCORE hc = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<HARDCORE>() : null;
            if (hc != null) hc.ForceEnterHardcore();
        }

        private void HandleOverdoseStackChanged(int stacks)
        {
            if (Stat.Instance == null || stacks == _appliedStacks) return;

            int delta = stacks - _appliedStacks;
            Stat.Instance.DoEffect(StatType.BleedBuildup, 0.05f * delta, 0f);
            Stat.Instance.DoEffect(StatType.CriticalDamage, 0.05f * delta, 0f);
            _appliedStacks = stacks;
        }
    }
}

[Serializable]
public class ElementalChaosEffect : ItemEffect
{
    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        public Runtime(ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem) { }

        public override void OnEquip()
        {
            CombatEventBus.OnStatusTick += HandleStatusTick;
            CombatEventBus.OnLightningHit += HandleLightningHit;
            CombatEventBus.OnFreezeShatter += HandleFreezeShatter;
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnStatusTick -= HandleStatusTick;
            CombatEventBus.OnLightningHit -= HandleLightningHit;
            CombatEventBus.OnFreezeShatter -= HandleFreezeShatter;
        }

        private void HandleStatusTick(StatusTickContext ctx)
        {
            if (ctx == null || ctx.damageSource != DamageSource.Burn || ctx.target == null) return;

            SHOCK shock = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SHOCK>() : null;
            if (shock != null) shock.AddShockStacks(ctx.target, 2);
        }

        private void HandleLightningHit(LightningHitContext ctx)
        {
            if (ctx == null || ctx.target == null) return;

            FREEZE freeze = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<FREEZE>() : null;
            if (freeze != null) freeze.AddChillStacks(ctx.target, 3);
        }

        private void HandleFreezeShatter(ShatterContext ctx)
        {
            if (ctx == null) return;

            IGNITE ignite = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<IGNITE>() : null;
            if (ignite == null) return;

            List<EnemyBase> targets = CombatHelper.FindEnemiesInRadius(ctx.position, 5f);
            for (int i = 0; i < targets.Count; i++)
            {
                ignite.ApplyBurnStats(targets[i]);
            }
        }
    }
}
