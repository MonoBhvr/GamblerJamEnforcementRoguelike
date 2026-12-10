using UnityEngine;

[CreateAssetMenu(menuName = "Character/Attack/Basic")]
public class BasicCharacterAttack : CharacterAttack
{
    public float skillMultiplier = 1f;

    public override bool Execute(PlayerManager player, EnemyBase[] targets)
    {
        if (player == null) return false;
        return player.TryBasicAttack(targets, skillMultiplier);
    }
}
