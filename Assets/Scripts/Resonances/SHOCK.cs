using System.Collections.Generic;
using UnityEngine;

public class SHOCK : Resonance
{
    protected override resonance_id DefaultId => resonance_id.SHOCK;

    private static readonly int[] ElectricStacksPerHit =
        { 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 11 };

    private static readonly int[] LightningRequiredStacks =
        { 0, 0, 0, 15, 15, 15, 15, 15, 15, 15, 15, 11 };

    private static readonly int[] LightningDamage =
        { 0, 0, 0, 500, 600, 700, 800, 900, 1100, 1300, 1500, 3300 };

    private static readonly float[] LightningChainRadius =
        { 0f, 0f, 0f, 2f, 2.3f, 2.6f, 2.9f, 3.2f, 3.5f, 4f, 4.5f, 11f };

    public override void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        base.OnAttackHit(enemies, isCritical);
        if (enemies == null || resonanceLv < 3) return;

        int level = Mathf.Clamp(resonanceLv, 0, ElectricStacksPerHit.Length - 1);
        Stat stat = Stat.Instance;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null || enemy.isDead) continue;

            int stacks = ElectricStacksPerHit[level];
            if (enemy.isBurning && stat != null && stat.burnBasicAttackShockStack > 0f)
            {
                stacks += Mathf.RoundToInt(stat.burnBasicAttackShockStack);
            }
            AddShockStacks(enemy, stacks);
        }
    }

    public void AddShockStacks(EnemyBase enemy, int amount)
    {
        if (enemy == null || enemy.isDead || amount <= 0) return;

        int level = Mathf.Clamp(resonanceLv, 0, LightningRequiredStacks.Length - 1);
        int baseRequired = LightningRequiredStacks[level];
        if (baseRequired <= 0) baseRequired = 15;

        int required = Mathf.Max(1, baseRequired + (Stat.Instance != null ? Mathf.RoundToInt(Stat.Instance.lightningRequiredStacks) : 0));
        enemy.shockStacks += amount;

        if (enemy.shockStacks >= required)
        {
            TriggerLightningAt(enemy.transform.position, false, enemy);
        }
    }

    public void TriggerLightningAt(Vector3 origin, bool resetStacksToOne = false, EnemyBase primaryTarget = null)
    {
        int level = Mathf.Clamp(resonanceLv, 0, LightningDamage.Length - 1);
        Stat stat = Stat.Instance;
        float radius = LightningChainRadius[level] + (stat != null ? stat.lightningChainRadius : 0f);
        if (radius <= 0f) radius = 2f;

        float baseDmg = (LightningDamage[level] > 0 ? LightningDamage[level] : 500) + (stat != null ? stat.lightningBaseDamage : 0f);
        int retain = 1 + (stat != null ? Mathf.Max(0, Mathf.RoundToInt(stat.lightningRetainStacks)) : 0);
        List<EnemyBase> targets = new List<EnemyBase>();
        HashSet<EnemyBase> seen = new HashSet<EnemyBase>();
        if (primaryTarget != null && !primaryTarget.isDead)
        {
            targets.Add(primaryTarget);
            seen.Add(primaryTarget);
        }
        else
        {
            foreach (EnemyBase enemy in CombatHelper.FindEnemiesInRadius(origin, radius))
            {
                if ((resetStacksToOne || enemy.shockStacks > 0) && seen.Add(enemy)) targets.Add(enemy);
            }
        }
        for (int i = 0; i < targets.Count; i++)
        {
            foreach (EnemyBase enemy in CombatHelper.FindEnemiesInRadius(targets[i].transform.position, radius))
            {
                if (enemy.shockStacks > 0 && seen.Add(enemy)) targets.Add(enemy);
            }
        }
        foreach (EnemyBase target in targets)
            target.shockStacks = resetStacksToOne ? 1 : target == primaryTarget ? 0 : retain;

        for (int i = 0; i < targets.Count; i++)
        {
            EnemyBase target = targets[i];
            if (target == null || target.isDead) continue;

            float mult = 1f;
            if (target.isFrozen && stat != null)
            {
                mult *= stat.frozenLightningDamageMultiplier;
            }

            DamageContext ctx = new DamageContext
            {
                target = target,
                baseDamage = baseDmg,
                multiplier = mult,
                source = DamageSource.Lightning
            };

            float dealt = target.TakeDamage(ctx);

            CombatEventBus.PublishLightningHit(new LightningHitContext
            {
                target = target,
                damage = dealt,
                position = target.transform.position,
                isChain = target != primaryTarget,
                inVoidExplosion = ctx.inVoidExplosion
            });
        }

        CombatEventBus.PublishLightningChain(targets.ToArray(), origin);
    }
}
