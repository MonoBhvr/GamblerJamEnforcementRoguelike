using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    public GameObject pausePanel;
    public GameObject gameOverPanel;
    public GameObject victoryPanel;
    public Button pauseResume;
    public Button pauseRestart;
    public Button pauseTitle;
    public Button gameOverRetry;
    public Button gameOverTitle;
    public Button victoryTitle;
    public TMP_Text victoryTime;

    private CanvasGroup _active;
    private float _shownAt;

    public static void Create()
    {
        if (Instance != null)
            return;
        GameUI prefab = Resources.Load<GameUI>("UI/GameUI");
        if (prefab != null)
            Instantiate(prefab);
    }

    private void Awake()
    {
        Instance = this;
        pauseResume.onClick.AddListener(Resume);
        pauseRestart.onClick.AddListener(GameFlow.Retry);
        pauseTitle.onClick.AddListener(GameFlow.ToTitle);
        gameOverRetry.onClick.AddListener(GameFlow.Retry);
        gameOverTitle.onClick.AddListener(GameFlow.ToTitle);
        victoryTitle.onClick.AddListener(GameFlow.ToTitle);
        HideAll();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private static void Resume()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.onESC = false;
    }

    public void Show(FlowScreen.Kind kind)
    {
        HideAll();
        GameObject panel = kind == FlowScreen.Kind.Pause ? pausePanel : kind == FlowScreen.Kind.GameOver ? gameOverPanel : victoryPanel;
        if (kind == FlowScreen.Kind.Victory && victoryTime != null)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(GameFlow.RunElapsed));
            victoryTime.text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        panel.SetActive(true);
        _active = panel.GetComponent<CanvasGroup>();
        _shownAt = Time.unscaledTime;
        if (_active != null)
            _active.alpha = 0f;
    }

    public void HideAll()
    {
        pausePanel.SetActive(false);
        gameOverPanel.SetActive(false);
        victoryPanel.SetActive(false);
        _active = null;
    }

    private void Update()
    {
        if (_active != null)
            _active.alpha = Mathf.Clamp01((Time.unscaledTime - _shownAt) * 4f);
    }
}
