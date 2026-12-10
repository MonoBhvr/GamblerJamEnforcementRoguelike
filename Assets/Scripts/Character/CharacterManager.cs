using System;
using System.Collections.Generic;
using UnityEngine;

public class CharacterManager : MonoBehaviour
{
    public static CharacterManager Instance { get; private set; }

    public List<CharacterSO> characters = new List<CharacterSO>();
    [SerializeField] private int startIndex;

    private int _currentIndex = -1;

    public CharacterSO Current => _currentIndex >= 0 && _currentIndex < characters.Count ? characters[_currentIndex] : null;
    public int CurrentIndex => _currentIndex;

    public event Action<CharacterSO> OnCharacterChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (characters.Count > 0) _currentIndex = Mathf.Clamp(startIndex, 0, characters.Count - 1);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        ApplyCurrent();
    }

    private void Update()
    {
        int count = Mathf.Min(characters.Count, 9);
        for (int i = 0; i < count; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SelectCharacter(i);
        }
    }

    public bool SelectCharacter(int index)
    {
        if (index < 0 || index >= characters.Count || characters[index] == null) return false;
        if (index == _currentIndex) return false;

        _currentIndex = index;
        ApplyCurrent();
        return true;
    }

    public bool SelectNext()
    {
        if (characters.Count == 0) return false;
        for (int step = 1; step < characters.Count; step++)
        {
            if (SelectCharacter((_currentIndex + step) % characters.Count)) return true;
        }
        return false;
    }

    public bool TryAttack(EnemyBase[] targets)
    {
        CharacterSO current = Current;
        PlayerManager player = PlayerManager.Instance;
        if (current == null || player == null) return false;
        return current.TryAttack(player, targets);
    }

    public int GetBaseResonanceCount(resonance_id id)
    {
        CharacterSO current = Current;
        if (current == null || id == resonance_id.NONE || current.baseResonance != id) return 0;
        return Mathf.Max(0, current.baseResonanceLevel);
    }

    private void ApplyCurrent()
    {
        CharacterSO current = Current;
        if (current == null) return;

        PlayerManager player = PlayerManager.Instance;
        if (player != null)
        {
            player.baseAttackDamage = current.baseAttackDamage;
            player.baseAttackRange = current.baseAttackRange;
            player.walkClip = current.walkClip;
        }

        ItemInventory.Instance?.RecalculateResonanceLevels();
        OnCharacterChanged?.Invoke(current);
    }
}
