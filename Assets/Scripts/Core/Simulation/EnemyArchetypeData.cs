using System;

public enum EnemyAttackKind
{
    None,
    Melee,
    Ranged
}

[Serializable]
public struct EnemyArchetypeData
{
    public string name;
    public ushort clipIndex;
    public float scale;
    public float radius;
    public float hp;
    public float moveSpeed;
    public EnemyAttackKind attack;
    public float damage;
    public float range;
    public float cooldown;
    public float windup;
    public int projectileCount;
    public float spread;
    public float projectileSpeed;
}
