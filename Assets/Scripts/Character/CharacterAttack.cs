using UnityEngine;

public abstract class CharacterAttack : ScriptableObject
{
    public abstract bool Execute(PlayerManager player, EnemyBase[] targets);
}
