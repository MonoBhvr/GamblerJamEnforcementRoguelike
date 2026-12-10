using System.Collections.Generic;
using System.Linq;
using Enforcement.HybridLighting;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    public static class TerrainDemoBuilder
    {
        [MenuItem("Tools/Layered Terrain Designer/데모 지형 만들기")]
        public static void Create()
        {
            var definition = CreateDefinition();
            if (!definition)
                return;
            var world = Object.FindFirstObjectByType<HybridWorld>();
            if (!world)
            {
                var worldObject = new GameObject("Hybrid World");
                Undo.RegisterCreatedObjectUndo(worldObject, "Create Hybrid World");
                world = worldObject.AddComponent<HybridWorld>();
                world.useHybridLighting = true;
                world.fog = true;
            }

            var terrainObject = new GameObject("Layered Terrain");
            Undo.RegisterCreatedObjectUndo(terrainObject, "Create Layered Terrain");
            terrainObject.transform.SetParent(world.transform, false);
            var terrain = terrainObject.AddComponent<LayeredTerrain>();
            terrain.definition = definition;
            terrain.Rebuild();
            Selection.activeGameObject = terrainObject;
            SceneView.RepaintAll();
            TerrainDesignerWindow.OpenFor(definition);
        }

        [MenuItem("Tools/Layered Terrain Designer/데모 지형 정의 저장")]
        public static void SaveDefinitionOnly()
        {
            CreateDefinition();
        }

        private static LayeredTerrainDefinition CreateDefinition()
        {
            const string folder = "Assets/LayeredTerrain/Demo";
            const string path = folder + "/DemoTerrain.asset";
            var existing = AssetDatabase.LoadAssetAtPath<LayeredTerrainDefinition>(path);
            if (existing)
                return existing;
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/LayeredTerrain", "Demo");

            var definition = ScriptableObject.CreateInstance<LayeredTerrainDefinition>();
            definition.BaseElevation = 0f;
            definition.LayerStep = 1.2f;
            definition.Ensure();
            definition.Layers[0].name = "바닥";
            definition.Layers[0].height = 1.2f;
            definition.Layers[0].color = new Color(0.32f, 0.42f, 0.28f);
            definition.Layers[0].polygons.Clear();
            definition.Layers[0].AddPolygon(Ring(14f, 0f));

            var middle = definition.AddLayer("중층", 2.4f);
            middle.color = new Color(0.46f, 0.4f, 0.26f);
            middle.polygons.Clear();
            middle.AddPolygon(Ring(9f, 12f));
            middle.AddPolygon(Ring(3.2f, 40f).Select(p => p + new Vector2(10f, 4f)));

            var tower = definition.AddLayer("탑", 4f);
            tower.color = new Color(0.55f, 0.5f, 0.42f);
            tower.polygons.Clear();
            tower.AddPolygon(Ring(4.5f, 30f));

            AssetDatabase.CreateAsset(definition, path);
            AssetDatabase.SaveAssets();
            return definition;
        }

        private static IEnumerable<Vector2> Ring(float radius, float rotation)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < 8; i++)
            {
                float angle = (rotation + i * 45f) * Mathf.Deg2Rad;
                points.Add(new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius) *
                    (i % 2 == 0 ? 1f : 0.72f));
            }
            return points;
        }
    }
}
