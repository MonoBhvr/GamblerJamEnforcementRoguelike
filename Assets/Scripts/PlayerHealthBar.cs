using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class PlayerHealthBar : MonoBehaviour
{
    public Image fill;
    public Image portrait;
    public Image resonanceIcon;
    public TMP_Text goldText;

    private float _shown = 1f;
    private CharacterSO _shownFor;
    private int _shownGold = -1;

    private void Update()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || fill == null)
            return;

        float max = Mathf.Max(1f, player.maxHp);
        _shown = Mathf.Lerp(_shown, Mathf.Clamp01(player.hp / max), Time.unscaledDeltaTime * 8f);
        fill.fillAmount = _shown;
        fill.color = player.hp > max ? new Color(1f, 0.85f, 0.35f) : Color.white;

        Stat stat = Stat.Instance;
        if (stat != null && goldText != null && stat.gold != _shownGold)
        {
            _shownGold = stat.gold;
            goldText.text = _shownGold.ToString("N0");
        }

        CharacterManager characters = CharacterManager.Instance;
        CharacterSO current = characters != null ? characters.Current : null;
        if (current == _shownFor)
            return;

        _shownFor = current;
        GameFlowConfig config = GameFlow.Config;
        CharacterEntry entry = config != null ? config.FindEntry(current) : null;
        Sprite sprite = entry != null ? entry.Portrait : null;
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
        resonanceIcon.sprite = entry != null ? entry.resonanceIcon : null;
        resonanceIcon.enabled = resonanceIcon.sprite != null;
        if (sprite != null)
            FitPortrait(sprite);
    }

    private void FitPortrait(Sprite sprite)
    {
        RectTransform disc = (RectTransform)portrait.rectTransform.parent;
        float height = disc.rect.height * 1.3f;
        RectTransform rect = portrait.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(height * sprite.rect.width / sprite.rect.height, height);
        rect.anchoredPosition = new Vector2(0f, -disc.rect.height * 0.02f);
    }
}
