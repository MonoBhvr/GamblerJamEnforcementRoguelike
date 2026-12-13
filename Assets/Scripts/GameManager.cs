using System;
using System.Collections;
using System.Collections.Generic;
using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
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
    public GameObject interactionPromptPrefab;

    public int chestPrice = 100;
    public float chestPriceRangePercent = 6f;

    public int[] shopRarityPrices = { 100, 200, 500, 700 };
    public int shopRerollPrice = 20;
    public int shopRerollIncrease = 10;

    public bool onESC = false;
    public bool onShop = false;
    public bool holdTime = false;

    public bool setupOnStart = true;
    public uint spawnSeed;
    public Chest[] chestPrefabs;
    public int chestCount = 20;
    public Shop shopPrefab;
    public ShopUI shopUI;
    public int shopCount = 3;
    public float spawnSpacing = 6f;
    public float minPlayerDistance = 5f;
    public bool bakeOcclusion = true;
    public LayeredTerrain terrain;
    public HybridWorld hybridWorld;
    public int startEnemyCount = -1;

    public GameSimulationController enemySimulation;
    public string nextStageScene;

    private GameState _state = GameState.Playing;
    private float _stateEnterTime;
    private float _stageStartTime;
    private int _legacyTotal;
    private bool _cleared;

    public GameState State => _state;
    public bool IsStageCleared => _cleared;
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
        if (setupOnStart && enemySimulation)
            enemySimulation.deferInitialSpawn = true;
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
        SetupStage();
        _legacyTotal = LegacyAlive;
    }

    void SetupStage()
    {
        if (!setupOnStart)
            return;

        if (bakeOcclusion)
            BakeTerrainOcclusion();

        var random = new Unity.Mathematics.Random(spawnSeed != 0 ? spawnSeed : (uint)Environment.TickCount | 1u);
        var placed = new List<Vector3>();
        if (chestPrefabs != null && chestPrefabs.Length > 0)
            for (int i = 0; i < chestCount; i++)
                PlaceRandom(chestPrefabs[random.NextInt(chestPrefabs.Length)], ref random, placed);
        if (shopPrefab)
            for (int i = 0; i < shopCount; i++)
            {
                var shop = PlaceRandom(shopPrefab, ref random, placed);
                if (shop && shopUI)
                    shop.shopUI = shopUI;
            }

        if (enemySimulation)
            enemySimulation.StartInitialSpawn(startEnemyCount >= 0 ? startEnemyCount : enemySimulation.initialEnemyCount,
                FindObjectsByType<EnemySpawnZone>(FindObjectsSortMode.InstanceID));
    }

    void BakeTerrainOcclusion()
    {
        if (!terrain)
            terrain = FindFirstObjectByType<LayeredTerrain>();
        if (!hybridWorld)
            hybridWorld = FindFirstObjectByType<HybridWorld>();
        if (!terrain || !hybridWorld)
            return;

        if (hybridWorld.field && terrain.staticOccluders)
            return;

        terrain.staticOccluders = true;
        terrain.Rebuild();
        var field = ScriptableObject.CreateInstance<HybridField>();
        try
        {
            field.Bake(hybridWorld.GetComponentsInChildren<HybridOccluder>(), hybridWorld.bakeCellSize,
                hybridWorld.bakeHorizon);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, hybridWorld);
            Destroy(field);
            return;
        }
        hybridWorld.field = field;
    }

    T PlaceRandom<T>(T prefab, ref Unity.Mathematics.Random random, List<Vector3> placed) where T : Component
    {
        if (!enemySimulation)
            return null;

        float minSq = spawnSpacing * spawnSpacing;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            if (!enemySimulation.TryGetRandomPoint(ref random, out Vector3 point, minPlayerDistance))
                return null;
            bool apart = true;
            foreach (Vector3 other in placed)
                if ((other - point).sqrMagnitude < minSq)
                {
                    apart = false;
                    break;
                }
            if (!apart)
                continue;

            placed.Add(point);
            return Instantiate(prefab, point, Quaternion.identity);
        }
        return null;
    }

    void Update()
    {
        switch (_state)
        {
            case GameState.Playing:
            case GameState.Paused:
            case GameState.Shop:
            case GameState.StageClear:
                UpdateActiveState();
                break;
            case GameState.GameOver:
                if (Input.GetKeyDown(KeyCode.R)) Restart();
                break;
        }

        Time.timeScale = (_state == GameState.Playing || _state == GameState.StageClear) && !holdTime ? 1f : 0f;
    }

    void UpdateActiveState()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null && player.isDead)
        {
            SetState(GameState.GameOver);
            return;
        }

        if (!_cleared && CheckStageCleared())
        {
            _cleared = true;
        }

        if (_cleared && Input.GetKeyDown(KeyCode.R))
        {
            Restart();
            return;
        }

        SetState(onShop ? GameState.Shop : onESC ? GameState.Paused : _cleared ? GameState.StageClear : GameState.Playing);
    }

    bool CheckStageCleared()
    {
        if (EnemiesTotal <= 0) return false;
        if (enemySimulation && !enemySimulation.initialPlacementDone) return false;
        return EnemiesAlive == 0;
    }

    public string ResolveNextStage()
    {
        if (!string.IsNullOrEmpty(nextStageScene))
            return nextStageScene;

        int next = SceneManager.GetActiveScene().buildIndex + 1;
        if (next < SceneManager.sceneCountInBuildSettings)
            return System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(next));
        return SceneManager.GetActiveScene().name;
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
        LoadStage(SceneManager.GetActiveScene().name, false);
    }

    public void LoadStage(string sceneName, bool pickItem = true)
    {
        SceneTransition.Begin(sceneName, pickItem ? itemList : null);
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
