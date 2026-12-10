using UnityEngine;
public enum resonance_id
{
    NONE,
    IGNITE,
    SHOCK,
    FREEZE,
    VOID,
    SUBCULTURE,
    NATURE,
    HARDCORE,
    VAMPIRE,
    CHANCE,
    CYBER,
    FAIRYTALE
}

public enum resonance_awaken
{
    NONE,
    REDLINE,
    OVERLOAD,
    ABSOLUTEZERO,
    SINGULARITY,
    DENPAOVERDOSE,
    SUPERBLOOM,
    EXTRATONE,
    BLOODRAVE,
    JACKPOT,
    FATALERROR,
    HAPPILYEVERAFTER
}

public class Resonance : ScriptableObject
{
    public resonance_id id;
    public int resonanceLv = 0;
    public Sprite[]  sprites;

    protected virtual resonance_id DefaultId => resonance_id.NONE;
    protected virtual void OnEnable()
    {
        if (DefaultId != resonance_id.NONE) id = DefaultId;
    }

    public virtual void Passive()
    {

    }

    public virtual void Active()
    {

    }

    public virtual void OnAttack()
    {

    }

    public virtual void OnAttackHit()
    {

    }

    public virtual void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        if (enemies == null) return;
        foreach (EnemyBase enemy in enemies)
        {
            if (enemy == null) continue;
            OnAttackHit();
            return;
        }
    }

    public virtual void LevelEffect()
    {

    }
}
