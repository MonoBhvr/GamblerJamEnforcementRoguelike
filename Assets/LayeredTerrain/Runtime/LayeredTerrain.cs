using System.Collections.Generic;
using Enforcement.HybridLighting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Enforcement.LayeredTerrain
{
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("Layered Terrain/Layered Terrain")]
    public sealed class LayeredTerrain : MonoBehaviour
    {
        private const string GeneratedName = "Layered Terrain (Generated)";
        private const int MaxOccluders = 8192;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int TerrainAtlasId = Shader.PropertyToID("_TerrainAtlas");
        private static readonly int TerrainCountId = Shader.PropertyToID("_TerrainAtlasCount");
        private static readonly int TerrainCellsId = Shader.PropertyToID("_TerrainAtlasCells");
        private static readonly int TerrainFlipId = Shader.PropertyToID("_TerrainFlipVariation");
        private static readonly int TerrainSeedId = Shader.PropertyToID("_TerrainSeed");
        private static readonly int TerrainCutoffId = Shader.PropertyToID("_TerrainCutoff");

        public LayeredTerrainDefinition definition;
        public Material surfaceMaterial;
        public bool generateOccluders = true;
        public bool staticOccluders;

        private readonly List<Mesh> generatedMeshes = new();
        private readonly List<Material> generatedMaterials = new();
        private Transform generatedRoot;
        private Material runtimeMaterial;
        private Material runtimeTemplate;
        private bool rebuildPending;
        private int builtLayers;
        private int builtOccluders;

        public int BuiltLayerCount => builtLayers;

        public int BuiltOccluderCount => builtOccluders;

        public Transform GeneratedRoot => generatedRoot;

        private void OnEnable()
        {
            Rebuild();
        }

        private void OnDisable()
        {
            Clear();
        }

        private void OnDestroy()
        {
            if (!runtimeMaterial)
                return;
            var material = runtimeMaterial;
            runtimeMaterial = null;
            if (Application.isPlaying)
                Destroy(material);
            else
                DestroyImmediate(material);
        }

        private void OnValidate()
        {
            rebuildPending = true;
        }

        private void Update()
        {
            if (!rebuildPending)
                return;
            rebuildPending = false;
            Rebuild();
        }

        [ContextMenu("Rebuild Terrain")]
        public void Rebuild()
        {
            Clear();
            builtLayers = 0;
            builtOccluders = 0;
            if (!definition || definition.Count == 0)
                return;

            var root = new GameObject(GeneratedName)
            {
                hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            root.transform.SetParent(transform, false);
            generatedRoot = root.transform;

            var sharedMaterial = ResolveMaterial();
            var topTriangles = generateOccluders ? new List<Vector3>() : null;
            var topFloors = generateOccluders ? new List<float>() : null;
            for (int i = 0; i < definition.Count; i++)
            {
                var layer = definition[i];
                if (layer == null || !layer.IsDrawable())
                    continue;
                topTriangles?.Clear();
                topFloors?.Clear();
                var mesh = TerrainMeshBuilder.CreateMesh(layer, definition.Layers, definition.BaseElevation, layer.name,
                    topTriangles, topFloors);
                if (mesh == null)
                    continue;
                generatedMeshes.Add(mesh);
                var go = new GameObject(layer.name)
                {
                    hideFlags = root.hideFlags,
                    layer = gameObject.layer
                };
                go.transform.SetParent(generatedRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = layer.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                var block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, layer.color);
                var atlas = TerrainTextureAtlas.Get(layer.textures);
                if (atlas != null)
                {
                    var material = new Material(sharedMaterial)
                    {
                        name = layer.name + " (Layered Terrain)",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    material.SetTexture(TerrainAtlasId, atlas.texture);
                    material.SetFloat(TerrainCountId, atlas.count);
                    material.SetVector(TerrainCellsId, new Vector4(atlas.columns, atlas.rows, 0f, 0f));
                    material.SetFloat(TerrainSeedId, atlas.seed);
                    material.SetFloat(TerrainFlipId, atlas.flipVariation ? 1f : 0f);
                    material.SetFloat(TerrainCutoffId, atlas.alphaCutoff);
                    material.SetColor(BaseColorId, layer.color);
                    generatedMaterials.Add(material);
                    renderer.sharedMaterial = material;
                }
                else
                {
                    renderer.sharedMaterial = sharedMaterial;
                }
                renderer.SetPropertyBlock(block);
                builtLayers++;

                if (layer.castShadows && topTriangles != null && topFloors != null)
                    BuildOccluders(topTriangles, topFloors, root.hideFlags);
            }
        }

        private void BuildOccluders(List<Vector3> triangles, List<float> floors, HideFlags flags)
        {
            for (int i = 0, f = 0; i + 2 < triangles.Count && builtOccluders < MaxOccluders; i += 3, f++)
            {
                float floor = f < floors.Count ? floors[f] : definition.BaseElevation;
                if (triangles[i].y - floor < 1e-4f)
                    continue;
                var go = new GameObject("Occluder")
                {
                    hideFlags = flags
                };
                go.transform.SetParent(generatedRoot, false);
                var occluder = go.AddComponent<HybridOccluder>();
                occluder.SetTriangularPrism(triangles[i], triangles[i + 1], triangles[i + 2], floor);
                occluder.bakeStatic = staticOccluders;
                builtOccluders++;
            }
        }

        private Material ResolveMaterial()
        {
            if (runtimeMaterial && runtimeTemplate == surfaceMaterial)
                return runtimeMaterial;
            if (runtimeMaterial)
            {
                if (Application.isPlaying)
                    Destroy(runtimeMaterial);
                else
                    DestroyImmediate(runtimeMaterial);
            }
            var shader = Shader.Find("Enforcement/Layered Terrain");
            if (!shader)
                shader = Shader.Find("Enforcement/Hybrid Lit");
            if (!shader)
                shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                shader = Shader.Find("Standard");
            runtimeMaterial = surfaceMaterial ? new Material(surfaceMaterial) : new Material(shader);
            if (shader && runtimeMaterial.shader != shader)
                runtimeMaterial.shader = shader;
            runtimeMaterial.name = "Layered Terrain Surface";
            runtimeMaterial.hideFlags = HideFlags.HideAndDontSave;
            runtimeTemplate = surfaceMaterial;
            return runtimeMaterial;
        }

        public void Clear()
        {
            if (generatedRoot)
            {
                var target = generatedRoot.gameObject;
                generatedRoot = null;
                if (Application.isPlaying)
                {
                    target.SetActive(false);
                    Destroy(target);
                }
                else
                    DestroyImmediate(target);
            }
            foreach (var mesh in generatedMeshes)
            {
                if (Application.isPlaying)
                    Destroy(mesh);
                else
                    DestroyImmediate(mesh);
            }
            generatedMeshes.Clear();
            foreach (var material in generatedMaterials)
            {
                if (!material)
                    continue;
                if (Application.isPlaying)
                    Destroy(material);
                else
                    DestroyImmediate(material);
            }
            generatedMaterials.Clear();
            builtLayers = 0;
            builtOccluders = 0;
        }

        private void OnDrawGizmosSelected()
        {
            if (!definition)
                return;
            for (int i = 0; i < definition.Count; i++)
            {
                var layer = definition[i];
                if (layer == null || !layer.HasShape())
                    continue;
                layer.EnsurePolygons();
                Gizmos.color = layer.visible ? layer.color : new Color(1, 1, 1, 0.25f);
                var matrix = Gizmos.matrix;
                Gizmos.matrix = transform.localToWorldMatrix;
                for (int n = 0; n < layer.polygons.Count; n++)
                {
                    var polygon = layer.polygons[n];
                    if (polygon?.points == null || polygon.points.Count < 2)
                        continue;
                    for (int p = 0; p < polygon.points.Count; p++)
                    {
                        var a = polygon.points[p];
                        var b = polygon.points[(p + 1) % polygon.points.Count];
                        Gizmos.DrawLine(new Vector3(a.x, layer.height, a.y), new Vector3(b.x, layer.height, b.y));
                    }
                }
                Gizmos.matrix = matrix;
            }
        }
    }
}
