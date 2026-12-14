using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class TitleMenu : MonoBehaviour
{
    public GameObject titlePanel;
    public GameObject selectPanel;
    public Button startButton;
    public Button quitButton;
    public Button backButton;
    public ScrollRect scroll;
    public RectTransform content;
    public CharacterCardView cardPrefab;

    private void Start()
    {
        Time.timeScale = 1f;
        startButton.onClick.AddListener(() => ShowSelect(true));
        quitButton.onClick.AddListener(GameFlow.Quit);
        backButton.onClick.AddListener(() => ShowSelect(false));
        BuildCards();
        ShowSelect(false);
    }

    private void ShowSelect(bool select)
    {
        titlePanel.SetActive(!select);
        selectPanel.SetActive(select);
        if (select)
            scroll.horizontalNormalizedPosition = 0f;
    }

    private void BuildCards()
    {
        GameFlowConfig config = GameFlow.Config;
        if (config == null || config.entries == null)
            return;

        var ordered = new List<CharacterEntry>();
        foreach (CharacterEntry entry in config.entries)
            if (entry != null && entry.character != null)
                ordered.Add(entry);
        ordered = ordered.OrderByDescending(e => e.HasSprite).ToList();

        foreach (CharacterEntry entry in ordered)
        {
            CharacterCardView card = Instantiate(cardPrefab, content);
            card.Bind(entry, Select);
        }
    }

    private static void Select(CharacterEntry entry)
    {
        GameFlow.SelectedCharacter = entry.character;
        GameFlow.StartRun();
    }
}
