using UnityEngine;

[CreateAssetMenu(menuName = "Character/Attack/Combat")]
public class CombatCharacterAttack : CharacterAttack
{
    public bool useMelee = true;
    public MeleeAttackData melee = new MeleeAttackData();

    public bool useProjectile;
    public ProjectileAttackData projectile = new ProjectileAttackData();

    public override bool Execute(PlayerManager player, EnemyBase[] targets)
    {
        if (player == null) return false;

        bool attacked = false;
        if (useMelee) attacked |= player.TryMeleeAttack(melee);
        if (useProjectile) attacked |= player.TryProjectileAttack(projectile);
        return attacked;
    }
}
