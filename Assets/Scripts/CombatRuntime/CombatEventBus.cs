using System;
using UnityEngine;

public static class CombatEventBus
{
    public static event Action<DamageContext> OnDamageCalculating;
    public static event Action<DamageContext, float> OnDamageDealt;
    public static event Action<EnemyBase, DamageContext> OnBasicAttackHit;
    public static event Action<EnemyBase, DamageContext> OnAnyHit;
    public static event Action<EnemyBase, Vector3> OnEnemyKilled;
    public static event Action<StatusTickContext> OnStatusTick;
    public static event Action<ShatterContext> OnFreezeShatter;
    public static event Action<LightningHitContext> OnLightningHit;
    public static event Action<EnemyBase[], Vector3> OnLightningChain;
    public static event Action<Vector3> OnVoidSkillUsed;
    public static event Action<VoidExplodeContext> OnVoidExplode;
    public static event Action<VoidPullContext> OnVoidPullTick;
    public static event Action<PillConsumedContext> OnPillConsumed;
    public static event Action<PlayerStateType> OnStateEntered;
    public static event Action<PlayerStateType> OnStateExited;
    public static event Action<int> OnOverdoseStackChanged;
    public static event Action OnDodge;
    public static event Action OnDash;
    public static event Action OnRouletteTriggered;
    public static event Action<float> OnHealthSacrificed;
    public static event Action<int> OnGoldGained;
    public static event Action<DeathContext> OnBeforeDeath;

    public static void PublishDamageCalculating(DamageContext ctx) => OnDamageCalculating?.Invoke(ctx);
    public static void PublishDamageDealt(DamageContext ctx, float finalDamage) => OnDamageDealt?.Invoke(ctx, finalDamage);
    public static void PublishBasicAttackHit(EnemyBase target, DamageContext ctx) => OnBasicAttackHit?.Invoke(target, ctx);
    public static void PublishAnyHit(EnemyBase target, DamageContext ctx) => OnAnyHit?.Invoke(target, ctx);
    public static void PublishEnemyKilled(EnemyBase enemy, Vector3 position) => OnEnemyKilled?.Invoke(enemy, position);
    public static void PublishStatusTick(StatusTickContext ctx) => OnStatusTick?.Invoke(ctx);
    public static void PublishFreezeShatter(ShatterContext ctx) => OnFreezeShatter?.Invoke(ctx);
    public static void PublishLightningHit(LightningHitContext ctx) => OnLightningHit?.Invoke(ctx);
    public static void PublishLightningChain(EnemyBase[] targets, Vector3 origin) => OnLightningChain?.Invoke(targets, origin);
    public static void PublishVoidSkillUsed(Vector3 position) => OnVoidSkillUsed?.Invoke(position);
    public static void PublishVoidExplode(VoidExplodeContext ctx) => OnVoidExplode?.Invoke(ctx);
    public static void PublishVoidPullTick(VoidPullContext ctx) => OnVoidPullTick?.Invoke(ctx);
    public static void PublishPillConsumed(PillConsumedContext ctx) => OnPillConsumed?.Invoke(ctx);
    public static void PublishStateEntered(PlayerStateType state) => OnStateEntered?.Invoke(state);
    public static void PublishStateExited(PlayerStateType state) => OnStateExited?.Invoke(state);
    public static void PublishOverdoseStackChanged(int stacks) => OnOverdoseStackChanged?.Invoke(stacks);
    public static void PublishDodge() => OnDodge?.Invoke();
    public static void PublishDash() => OnDash?.Invoke();
    public static void PublishRouletteTriggered() => OnRouletteTriggered?.Invoke();
    public static void PublishHealthSacrificed(float amount) => OnHealthSacrificed?.Invoke(amount);
    public static void PublishGoldGained(int amount) => OnGoldGained?.Invoke(amount);
    public static void PublishBeforeDeath(DeathContext ctx) => OnBeforeDeath?.Invoke(ctx);
}
