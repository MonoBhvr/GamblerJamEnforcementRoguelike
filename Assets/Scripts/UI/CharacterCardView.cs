using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CharacterCardView : MonoBehaviour
{
    public Image portrait;
    public Image resonanceIcon;
    public Image band;
    public TMP_Text nameText;
    public GameObject wipTag;
    public Button selectButton;

    public void Bind(CharacterEntry entry, Action<CharacterEntry> onSelect)
    {
        CharacterSO character = entry.character;
        nameText.text = character.characterName.ToUpperInvariant();

        Sprite sprite = entry.Portrait;
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
        portrait.color = entry.HasSprite ? Color.white : Color.black;
        resonanceIcon.sprite = entry.resonanceIcon;
        resonanceIcon.enabled = entry.resonanceIcon != null;
        Color accent = entry.HasSprite ? entry.accent : Color.gray;
        band.color = Color.Lerp(new Color(0.08f, 0.09f, 0.14f), accent, 0.4f);
        wipTag.SetActive(!entry.HasSprite);

        selectButton.onClick.RemoveAllListeners();
        selectButton.onClick.AddListener(() => onSelect(entry));
    }
}
