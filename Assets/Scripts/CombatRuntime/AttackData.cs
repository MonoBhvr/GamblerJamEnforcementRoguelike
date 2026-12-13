using System;
using UnityEngine;

public enum CombatTeam
{
    Player,
    Enemy
}

public enum ProjectilePattern
{
    Spread,
    Ring
}

[Serializable]
public class MeleeAttackData
{
    [Min(0.1f)] public float radius = 2f;
    [Range(10f, 360f)] public float arcAngle = 360f;
    [Min(0f)] public float damageMultiplier = 1f;
    [Min(0.05f)] public float cooldown = 1f;
    [Min(0f)] public float windup;
    [Min(1)] public int maxTargets = 8;
}

[Serializable]
public class ProjectileAttackData
{
    public GameObject prefab;
    public ProjectilePattern pattern = ProjectilePattern.Spread;
    [Min(1)] public int count = 1;
    [Range(0f, 360f)] public float spreadAngle = 30f;
    public float spiralStep;
    [Min(0.1f)] public float speed = 12f;
    [Min(0.1f)] public float lifetime = 3f;
    [Min(0.05f)] public float hitRadius = 0.3f;
    [Min(0)] public int pierce;
    [Min(0.1f)] public float range = 10f;
    [Min(0f)] public float damageMultiplier = 1f;
    [Min(0.05f)] public float cooldown = 1f;
    public float spawnHeight = 0.5f;
}
