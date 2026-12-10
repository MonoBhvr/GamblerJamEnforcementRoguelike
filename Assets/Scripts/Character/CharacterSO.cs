using UnityEngine;

[CreateAssetMenu(menuName = "Character/Character")]
public class CharacterSO : ScriptableObject
{
    public const int DefaultBaseResonanceLevel = 3;

    public string characterName;
    public Sprite portrait;
    public ushort walkClip;

    public resonance_id baseResonance = resonance_id.NONE;
    public int baseResonanceLevel = DefaultBaseResonanceLevel;

    public float baseAttackDamage = 100f;
    public float baseAttackRange = 5f;

    public CharacterAttack attack;

    public bool TryAttack(PlayerManager player, EnemyBase[] targets)
    {
        if (attack == null) return player != null && player.TryBasicAttack(targets);
        return attack.Execute(player, targets);
    }
}
