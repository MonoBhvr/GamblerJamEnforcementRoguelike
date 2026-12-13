using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OpenSceneOcclusionBaker
{
    [MenuItem("Tools/Occlusion/Bake Open Scene")]
    public static void Bake()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var world = Object.FindFirstObjectByType<HybridWorld>();
        var terrain = Object.FindFirstObjectByType<LayeredTerrain>();
        if (!world || !terrain)
        {
            Debug.LogError("HybridWorld or LayeredTerrain missing.");
            return;
        }

        terrain.staticOccluders = true;
        terrain.Rebuild();

        string path = "Assets/CustomTerrain/" + scene.name + "Occlusion.asset";
        var field = AssetDatabase.LoadAssetAtPath<HybridField>(path);
        bool created = !field;
        if (created)
            field = ScriptableObject.CreateInstance<HybridField>();
        field.Bake(world.GetComponentsInChildren<HybridOccluder>(), world.bakeCellSize, world.bakeHorizon);
        if (created)
            AssetDatabase.CreateAsset(field, path);
        else
            EditorUtility.SetDirty(field);

        world.field = field;
        EditorUtility.SetDirty(world);
        EditorUtility.SetDirty(terrain);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Occlusion baked: " + path);
    }

    [MenuItem("Tools/Occlusion/Bake All Stage Scenes")]
    public static void BakeAllStages()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Scene Stage", new[] { "Assets/Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.Text.RegularExpressions.Regex.IsMatch(path, @"Stage\d+\.unity$")) continue;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Bake();
        }
    }
}
