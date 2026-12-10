using UnityEngine;

public enum DamageSource
{
    BasicAttack,
    Burn,
    Bleed,
    Shatter,
    Lightning,
    Void,
    Stardust,
    NatureZone,
    Pill,
    ArtificialAngel
}

public enum StatusSource
{
    Generic,
    GrotesqueBlood
}

public enum PlayerStateType
{
    Overdose,
    Hardcore,
    NatureZone,
    Airborne
}

public enum GameFlagType
{
    FreezeAtFiveChill,
    AllowPillOverheal,
    EnableVoidStardust
}

public class DamageContext
{
    public EnemyBase target;
    public float baseDamage;
    public float multiplier = 1f;
    public float bonusLifeSteal;
    public float armorPenetration;
    public bool isCritical;
    public bool ignoreDefense;
    public DamageSource source;
    public StatusSource statusSource;
    public bool inVoidExplosion;
}

public class StatusTickContext
{
    public EnemyBase target;
    public float damage;
    public DamageSource damageSource;
    public StatusSource statusSource;
}

public class DeathContext
{
    public bool isPrevented { get; private set; }
    public float healRatio { get; private set; }

    public void PreventDeath(float ratio)
    {
        isPrevented = true;
        healRatio = Mathf.Max(healRatio, ratio);
    }
}

public class PillConsumedContext
{
    public EnemyBase target;
    public float healAmount;
}

public class ShatterContext
{
    public EnemyBase target;
    public float damage;
    public Vector3 position;
}

public class LightningHitContext
{
    public EnemyBase target;
    public float damage;
    public Vector3 position;
    public bool isChain;
    public bool inVoidExplosion;
}

public class VoidPullContext
{
    public EnemyBase target;
    public SmallVoidZone zone;
    public float deltaTime;
}

public class VoidExplodeContext
{
    public Vector3 position;
    public float radius;
    public EnemyBase[] enemies;
}
