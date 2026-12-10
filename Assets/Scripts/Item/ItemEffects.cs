using System;
using UnityEngine;

public abstract class ItemEffectRuntime
{
    protected readonly ItemInventory Inventory;
    protected readonly ItemSO OwnerItem;

    protected ItemEffectRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        Inventory = inventory;
        OwnerItem = ownerItem;
    }

    public virtual void OnEquip() { }
    public virtual void OnTick(float dt) { }
    public virtual void OnUnequip() { }
}

[Serializable]
public abstract class ItemEffect
{
    public virtual ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new LegacyRuntime(this, inventory, ownerItem);
    }

    public virtual void OnEquip() { }
    public virtual void OnUnequip() { }

    private sealed class LegacyRuntime : ItemEffectRuntime
    {
        private readonly ItemEffect _effect;

        public LegacyRuntime(ItemEffect effect, ItemInventory inventory, ItemSO ownerItem) : base(inventory, ownerItem)
        {
            _effect = effect;
        }

        public override void OnEquip() => _effect.OnEquip();
        public override void OnUnequip() => _effect.OnUnequip();
    }
}

[Serializable]
public class StatModifierEffect : ItemEffect
{
    public StatType statType;
    public float amount;

    public override void OnEquip()
    {
        if (Stat.Instance != null) Stat.Instance.DoEffect(statType, amount, 0f);
    }

    public override void OnUnequip()
    {
        if (Stat.Instance != null) Stat.Instance.RemoveEffect(statType, amount);
    }
}

[Serializable]
public class ConditionalStatEffect : ItemEffect
{
    public PlayerStateType requiredState;
    public StatType statType;
    public float amount;

    public override ItemEffectRuntime CreateRuntime(ItemInventory inventory, ItemSO ownerItem)
    {
        return new Runtime(inventory, ownerItem, requiredState, statType, amount);
    }

    private sealed class Runtime : ItemEffectRuntime
    {
        private readonly PlayerStateType _requiredState;
        private readonly StatType _statType;
        private readonly float _amount;
        private bool _applied;

        public Runtime(ItemInventory inventory, ItemSO ownerItem, PlayerStateType requiredState, StatType statType, float amount)
            : base(inventory, ownerItem)
        {
            _requiredState = requiredState;
            _statType = statType;
            _amount = amount;
        }

        public override void OnEquip()
        {
            CombatEventBus.OnStateEntered += HandleStateEntered;
            CombatEventBus.OnStateExited += HandleStateExited;
            if (IsStateCurrentlyActive()) Apply();
        }

        public override void OnUnequip()
        {
            CombatEventBus.OnStateEntered -= HandleStateEntered;
            CombatEventBus.OnStateExited -= HandleStateExited;
            Remove();
        }

        private void HandleStateEntered(PlayerStateType state)
        {
            if (state == _requiredState) Apply();
        }

        private void HandleStateExited(PlayerStateType state)
        {
            if (state == _requiredState) Remove();
        }

        private bool IsStateCurrentlyActive()
        {
            switch (_requiredState)
            {
                case PlayerStateType.Overdose:
                    SUBCULTURE sub = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SUBCULTURE>() : null;
                    return sub != null && sub.isOverdoseActive;
                case PlayerStateType.Hardcore:
                    HARDCORE hc = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<HARDCORE>() : null;
                    return hc != null && hc.isHardcoreActive;
                case PlayerStateType.NatureZone:
                    return PlayerManager.Instance != null && CombatHelper.GetContainingNatureZone(PlayerManager.Instance.transform.position) != null;
                case PlayerStateType.Airborne:
                    return PlayerManager.Instance != null && PlayerManager.Instance.isAirborne;
                default:
                    return false;
            }
        }

        private void Apply()
        {
            if (_applied || Stat.Instance == null) return;

            Stat.Instance.DoEffect(_statType, _amount, 0f);
            _applied = true;
        }

        private void Remove()
        {
            if (!_applied || Stat.Instance == null) return;

            Stat.Instance.RemoveEffect(_statType, _amount);
            _applied = false;
        }
    }
}

[Serializable]
public class FlagEffect : ItemEffect
{
    public GameFlagType flagType;

    public override void OnEquip()
    {
        if (Stat.Instance != null) Stat.Instance.AddFlag(flagType);
    }

    public override void OnUnequip()
    {
        if (Stat.Instance != null) Stat.Instance.RemoveFlag(flagType);
    }
}
