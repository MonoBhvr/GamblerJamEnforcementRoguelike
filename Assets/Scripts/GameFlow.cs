using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameFlow
{
    public const string ConfigResource = "GameFlowConfig";

    private static GameFlowConfig _config;
    private static float _runStart;
    private static CharacterSO _selected;

    public static GameFlowConfig Config
    {
        get
        {
            if (_config == null)
                _config = Resources.Load<GameFlowConfig>(ConfigResource);
            return _config;
        }
    }

    public static CharacterSO SelectedCharacter
    {
        get => _selected;
        set => _selected = value;
    }

    public static string TitleScene => Config != null && !string.IsNullOrEmpty(Config.titleScene) ? Config.titleScene : "Title";
    public static float RunElapsed => Time.realtimeSinceStartup - _runStart;

    public static string FirstStage =>
        Config != null && Config.stages != null && Config.stages.Length > 0 ? Config.stages[0] : null;

    public static int StageIndex(string scene)
    {
        if (Config == null || Config.stages == null)
            return -1;
        return Array.IndexOf(Config.stages, scene);
    }

    public static bool IsFinalStage(string scene)
    {
        int index = StageIndex(scene);
        return index >= 0 && index == Config.stages.Length - 1;
    }

    public static string NextStage(string scene)
    {
        int index = StageIndex(scene);
        if (index < 0 || index + 1 >= Config.stages.Length)
            return null;
        return Config.stages[index + 1];
    }

    public static SpriteBoss BossFor(string scene)
    {
        if (Config == null || Config.bosses == null)
            return null;
        foreach (StageBossEntry entry in Config.bosses)
            if (entry != null && entry.scene == scene)
                return entry.prefab;
        return null;
    }

    public static float EnemyMultiplier(string scene)
    {
        int index = StageIndex(scene);
        if (index < 0 || Config == null)
            return 1f;
        return 1f + Config.enemyGrowthPerStage * index;
    }

    public static void StartRun()
    {
        string first = FirstStage;
        if (string.IsNullOrEmpty(first) || SceneTransition.Busy)
            return;
        _runStart = Time.realtimeSinceStartup;
        SceneTransition.Begin(first, null, () =>
        {
            FlowScreen.Hide();
            Time.timeScale = 1f;
        });
    }

    public static void Retry()
    {
        StartRun();
    }

    public static void ToTitle()
    {
        if (SceneTransition.Busy)
            return;
        SceneTransition.CoverThen(() =>
        {
            FlowScreen.Hide();
            Time.timeScale = 1f;
            SceneManager.LoadScene(TitleScene);
        });
    }

    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnFirstSceneLoaded()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        if (scene.name == TitleScene)
            Time.timeScale = 1f;
        else if (StageIndex(scene.name) >= 0)
            GameUI.Create();
    }
}

public static class FlowScreen
{
    public enum Kind
    {
        Pause,
        GameOver,
        Victory
    }

    public static void Show(Kind kind)
    {
        if (GameUI.Instance != null)
            GameUI.Instance.Show(kind);
    }

    public static void Hide()
    {
        if (GameUI.Instance != null)
            GameUI.Instance.HideAll();
    }
}
