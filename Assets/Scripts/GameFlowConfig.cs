using System;
using UnityEngine;

[Serializable]
public class StageBossEntry
{
    public string scene;
    public SpriteBoss prefab;
}

[Serializable]
public class CharacterEntry
{
    public CharacterSO character;
    public Texture2D portraitSheet;
    public Rect portraitRect;
    public Sprite resonanceIcon;
    public Color accent = Color.gray;

    [NonSerialized] private Sprite _portrait;

    public bool HasSprite => character != null && character.walkClip != 0;

    public Sprite Portrait
    {
        get
        {
            if (_portrait == null && portraitSheet != null && portraitRect.width > 0f)
                _portrait = Sprite.Create(portraitSheet, portraitRect, new Vector2(0.5f, 0.5f), 100f);
            return _portrait;
        }
    }
}

[CreateAssetMenu(menuName = "Enforcement/Game Flow Config", fileName = "GameFlowConfig")]
public class GameFlowConfig : ScriptableObject
{
    public string titleScene = "Title";
    public string[] stages;
    [Min(0f)] public float enemyGrowthPerStage = 0.3f;
    public StageBossEntry[] bosses;
    public CharacterEntry[] entries;

    public CharacterEntry FindEntry(CharacterSO character)
    {
        if (entries == null || character == null)
            return null;
        foreach (CharacterEntry entry in entries)
            if (entry != null && entry.character == character)
                return entry;
        return null;
    }
}
