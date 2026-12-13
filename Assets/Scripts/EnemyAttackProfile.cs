using UnityEngine;

[CreateAssetMenu(menuName = "Enemy/Attack Profile")]
public class EnemyAttackProfile : ScriptableObject
{
    [Min(0f)] public float damage = 50f;

    public bool useMelee = true;
    public MeleeAttackData melee = new MeleeAttackData { radius = 1.5f, cooldown = 1.5f, windup = 0.3f };

    public bool useProjectile;
    public ProjectileAttackData projectile = new ProjectileAttackData { cooldown = 2f, range = 8f };
}
