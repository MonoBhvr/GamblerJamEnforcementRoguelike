using UnityEngine;

[CreateAssetMenu(menuName = "Character/Character")]
public class CharacterSO : ScriptableObject
{
    public const int DefaultBaseResonanceLevel = 3;

    public string characterName;
    public Sprite portrait;
    public ushort walkClip;
    public float bobAmplitude;
    public float bobSpeed = 3f;

    public resonance_id baseResonance = resonance_id.NONE;
    public int baseResonanceLevel = DefaultBaseResonanceLevel;

    public float baseAttackDamage = 100f;
    public float baseAttackRange = 5f;

    public CharacterAttack attack;
    public bool useManualMeleeAttack;
    public ushort manualAttackClip;
    public int manualSecondAttackClip = -1;
    public int manualThirdAttackClip = -1;
    [Min(0.01f)] public float manualAttackSpriteScale = 1f;

    internal int ManualComboLength => manualSecondAttackClip < 0 ? 1 : manualThirdAttackClip < 0 ? 2 : 3;

    internal ushort GetManualAttackClip(int step) => step switch
    {
        1 => (ushort)manualSecondAttackClip,
        2 => (ushort)manualThirdAttackClip,
        _ => manualAttackClip
    };

    public bool TryAttack(PlayerManager player, EnemyBase[] targets)
    {
        if (attack == null) return player != null && player.TryBasicAttack(targets);
        return attack.Execute(player, targets);
    }
}
