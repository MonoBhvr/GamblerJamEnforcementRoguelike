using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    internal sealed class TerrainDefinitionPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<LayeredTerrainDefinition> Pending = new();

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (var path in importedAssets)
                if (path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(LayeredTerrainDefinition))
                {
                    var definition = AssetDatabase.LoadAssetAtPath<LayeredTerrainDefinition>(path);
                    if (definition)
                        Pending.Add(definition);
                }

            if (Pending.Count == 0)
                return;

            EditorApplication.delayCall -= RebuildOpenTerrains;
            EditorApplication.delayCall += RebuildOpenTerrains;
        }

        private static void RebuildOpenTerrains()
        {
            foreach (var terrain in Object.FindObjectsByType<LayeredTerrain>(FindObjectsSortMode.None))
                if (terrain.isActiveAndEnabled && Pending.Contains(terrain.definition))
                    terrain.Rebuild();

            Pending.Clear();
            SceneView.RepaintAll();
        }
    }
}
