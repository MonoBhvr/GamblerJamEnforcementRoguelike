using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Playing,
    Paused,
    Shop,
    GameOver,
    StageClear
}

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public ItemList itemList;

    public int chestPrice = 100;
    public float chestPriceRangePercent = 6f;

    public int[] shopRarityPrices = { 50, 100, 200, 400 };
    public int shopRerollPrice = 20;
    public int shopRerollIncrease = 10;

    public bool onESC = false;
    public bool onShop = false;

    public GameSimulationController enemySimulation;
    public string nextStageScene;
    public float stageClearDelay = 3f;
    public bool showStateOverlay = true;

    private GameState _state = GameState.Playing;
    private float _stateEnterTime;
    private float _stageStartTime;
    private int _legacyTotal;

    public GameState State => _state;
    public bool IsPlaying => _state == GameState.Playing;
    public float StageElapsed => Time.time - _stageStartTime;
    public int EnemiesKilled => enemySimulation ? enemySimulation.killedCount : 0;
    public int EnemiesTotal => (enemySimulation ? enemySimulation.initialEnemyTotal : 0) + _legacyTotal;
    public int EnemiesAlive => SimulationAlive + LegacyAlive;
    public int EnemiesChasing => enemySimulation ? enemySimulation.aggroCount : 0;

    private int SimulationAlive => enemySimulation ? enemySimulation.enemyCount + enemySimulation.waitingEnemyCount : 0;

    private int LegacyAlive
    {
        get
        {
            int alive = 0;
            foreach (EnemyBase enemy in EnemyBase.ActiveEnemies)
                if (enemy != null && !enemy.isDead) alive++;
            return alive;
        }
    }

    public event Action<GameState, GameState> StateChanged;
    public event Action<Vector3> EnemyKilled;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (!enemySimulation)
            enemySimulation = FindFirstObjectByType<GameSimulationController>();
    }

    void OnEnable()
    {
        if (enemySimulation)
            enemySimulation.EnemyKilled += HandleEnemyKilled;
    }

    void OnDisable()
    {
        if (enemySimulation)
            enemySimulation.EnemyKilled -= HandleEnemyKilled;
    }

    void Start()
    {
        _stageStartTime = Time.time;
        _legacyTotal = LegacyAlive;
    }

    void Update()
    {
        switch (_state)
        {
            case GameState.Playing:
            case GameState.Paused:
            case GameState.Shop:
                UpdateActiveState();
                break;
            case GameState.GameOver:
                if (Input.GetKeyDown(KeyCode.R)) Restart();
                break;
            case GameState.StageClear:
                if (!string.IsNullOrEmpty(nextStageScene) && Time.unscaledTime - _stateEnterTime >= stageClearDelay)
                    LoadStage(nextStageScene);
                else if (Input.GetKeyDown(KeyCode.R))
                    Restart();
                break;
        }

        Time.timeScale = _state == GameState.Playing ? 1f : 0f;
    }

    void UpdateActiveState()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null && player.isDead)
        {
            SetState(GameState.GameOver);
            return;
        }

        if (IsStageCleared())
        {
            SetState(GameState.StageClear);
            return;
        }

        SetState(onShop ? GameState.Shop : onESC ? GameState.Paused : GameState.Playing);
    }

    bool IsStageCleared()
    {
        if (EnemiesTotal <= 0) return false;
        if (enemySimulation && !enemySimulation.initialPlacementDone) return false;
        return EnemiesAlive == 0;
    }

    void HandleEnemyKilled(Vector3 position)
    {
        EnemyKilled?.Invoke(position);
    }

    void SetState(GameState next)
    {
        if (_state == next) return;

        GameState previous = _state;
        _state = next;
        _stateEnterTime = Time.unscaledTime;
        StateChanged?.Invoke(previous, next);
    }

    public void Restart()
    {
        LoadStage(SceneManager.GetActiveScene().name);
    }

    public void LoadStage(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    void OnGUI()
    {
        if (!showStateOverlay) return;
        if (_state != GameState.GameOver && _state != GameState.StageClear) return;

        string title = _state == GameState.GameOver ? "GAME OVER" : "STAGE CLEAR";
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 48,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 80f), title, style);
        style.fontSize = 22;
        GUI.Label(new Rect(0f, Screen.height * 0.35f + 80f, Screen.width, 40f), "R : Restart", style);
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
        }
    }
}
