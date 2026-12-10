using UnityEngine;
using System.Collections.Generic;

public enum Rarity
{
    Common,
    Rare,
    Epic,
    Legendary
}

[CreateAssetMenu(menuName = "Game/Item")]
public class ItemSO : ScriptableObject
{
    public int itemId;
    public string itemName;
    public Rarity rarity;
    public Sprite icon;
    public List<resonance_id> tags;
    public bool replacementOnly;

    [SerializeReference, SubclassSelector]
    public List<ItemEffect> effects = new();
}
