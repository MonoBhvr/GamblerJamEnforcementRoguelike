using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PursuitArenaOcclusionBaker
{
    private const string ScenePath = "Assets/Scenes/EnemyPursuitTestLarge.unity";
    private const string FieldPath = "Assets/CustomTerrain/PursuitArenaOcclusion.asset";
    private const float CellSize = 1.25f;

    [MenuItem("Tools/Pursuit Arena/Bake Occlusion Field")]
    public static void Bake()
    {
        PursuitArenaDungeonSetup.Apply();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = Object.FindFirstObjectByType<HybridWorld>();
        var terrain = Object.FindFirstObjectByType<LayeredTerrain>();
        if (!world || !terrain)
            throw new System.InvalidOperationException("HybridWorld or LayeredTerrain missing.");

        terrain.staticOccluders = true;
        terrain.Rebuild();

        var field = AssetDatabase.LoadAssetAtPath<HybridField>(FieldPath);
        bool created = !field;
        if (created)
            field = ScriptableObject.CreateInstance<HybridField>();
        world.bakeCellSize = CellSize;
        field.Bake(world.GetComponentsInChildren<HybridOccluder>(), CellSize, world.bakeHorizon);
        if (created)
            AssetDatabase.CreateAsset(field, FieldPath);
        else
            EditorUtility.SetDirty(field);
        world.field = field;
        EditorUtility.SetDirty(world);
        EditorUtility.SetDirty(terrain);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Pursuit arena occlusion baked");
    }
}
