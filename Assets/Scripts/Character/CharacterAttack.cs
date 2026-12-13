using UnityEngine;

public abstract class CharacterAttack : ScriptableObject
{
    public DroneAttack[] dronePrefabs;

    public abstract bool Execute(PlayerManager player, EnemyBase[] targets);
}
