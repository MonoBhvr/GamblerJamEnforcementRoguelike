using System;
using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    [CreateAssetMenu(menuName = "Layered Terrain/Terrain Definition", fileName = "TerrainDefinition")]
    public sealed class LayeredTerrainDefinition : ScriptableObject
    {
        [SerializeField] private float baseElevation;
        [SerializeField] private float layerStep = 1f;
        [SerializeField] private List<TerrainLayer> layers = new();

        public float BaseElevation
        {
            get => baseElevation;
            set => baseElevation = value;
        }

        public float LayerStep
        {
            get => layerStep;
            set => layerStep = Mathf.Max(0.01f, value);
        }

        public IReadOnlyList<TerrainLayer> Layers => layers;

        public int Count => layers?.Count ?? 0;

        public TerrainLayer this[int index] =>
            layers != null && index >= 0 && index < layers.Count ? layers[index] : null;

        private void OnEnable()
        {
            layers ??= new List<TerrainLayer>();
        }

        public void Ensure()
        {
            layers ??= new List<TerrainLayer>();
            for (int i = 0; i < layers.Count; i++)
            {
                layers[i] ??= new TerrainLayer { name = "Layer " + i };
                layers[i].EnsurePolygons();
            }
            if (layers.Count == 0)
            {
                var layer = NewLayer("Layer 0", baseElevation + layerStep);
                layer.polygons.Add(new TerrainPolygon
                {
                    points = new List<Vector2>
                    {
                        new Vector2(-5f, -5f), new Vector2(5f, -5f), new Vector2(5f, 5f), new Vector2(-5f, 5f)
                    }
                });
                layers.Add(layer);
            }
        }

        public TerrainLayer NewLayer(string layerName, float height)
        {
            float hue = Mathf.Repeat(layers.Count * 0.11f + 0.24f, 1f);
            return new TerrainLayer
            {
                name = layerName,
                height = height,
                color = Color.HSVToRGB(hue, 0.32f, 0.68f),
                polygons = new List<TerrainPolygon>()
            };
        }

        public TerrainLayer AddLayer(string layerName = null, float? height = null)
        {
            layers ??= new List<TerrainLayer>();
            int index = layers.Count;
            float top = index == 0 ? baseElevation : layers[index - 1].height;
            float next = height ?? top + layerStep;
            var layer = NewLayer(layerName ?? "Layer " + index, next);
            var source = index > 0 ? layers[index - 1] : null;
            if (source != null)
            {
                source.EnsurePolygons();
                for (int i = 0; i < source.polygons.Count; i++)
                    if (source.polygons[i] != null && source.polygons[i].HasShape())
                        layer.polygons.Add(source.polygons[i].Clone());
            }
            layers.Add(layer);
            return layer;
        }

        public TerrainLayer InsertBorderWallLayer(int sourceIndex, float thickness)
        {
            var source = this[sourceIndex];
            if (source == null || !source.HasShape())
                return null;
            source.EnsurePolygons();
            var wall = NewLayer(source.name + " Wall", source.height + layerStep);
            wall.color = Color.Lerp(source.color, new Color(0.25f, 0.22f, 0.2f), 0.5f);
            for (int p = 0; p < source.polygons.Count; p++)
            {
                var polygon = source.polygons[p];
                if (polygon == null || !polygon.HasShape())
                    continue;
                var outer = new List<Vector2>(polygon.points);
                PolygonUtility.Sanitize(outer, 0.0005f);
                if (outer.Count < 3)
                    continue;
                var area = PolygonUtility.Bounds(outer);
                float limit = Mathf.Min(area.width, area.height) * 0.45f;
                float width = Mathf.Clamp(thickness, 0.02f, Mathf.Max(0.02f, limit));
                var inner = new List<Vector2>(outer);
                PolygonUtility.Inset(outer, 0.002f);
                PolygonUtility.Inset(inner, width);
                for (int i = 0; i < outer.Count; i++)
                {
                    int next = (i + 1) % outer.Count;
                    var piece = new TerrainPolygon
                    {
                        points = new List<Vector2> { outer[i], outer[next], inner[next], inner[i] }
                    };
                    if (piece.HasShape())
                        wall.polygons.Add(piece);
                }
            }
            if (wall.polygons.Count == 0)
                return null;
            layers.Insert(Mathf.Clamp(sourceIndex + 1, 0, layers.Count), wall);
            return wall;
        }

        public void InsertLayer(int index, TerrainLayer layer)
        {
            layers ??= new List<TerrainLayer>();
            layers.Insert(Mathf.Clamp(index, 0, layers.Count), layer);
        }

        public bool RemoveLayer(int index)
        {
            if (layers == null || index < 0 || index >= layers.Count)
                return false;
            layers.RemoveAt(index);
            return true;
        }

        public void MoveLayer(int from, int to)
        {
            if (layers == null || from < 0 || from >= layers.Count)
                return;
            to = Mathf.Clamp(to, 0, layers.Count - 1);
            if (from == to)
                return;
            var layer = layers[from];
            layers.RemoveAt(from);
            layers.Insert(to, layer);
        }

        public void ApplyUniformHeights()
        {
            if (layers == null)
                return;
            for (int i = 0; i < layers.Count; i++)
                layers[i].height = baseElevation + layerStep * (i + 1);
        }

        public float SupportHeight(int index, Vector2 point)
        {
            return TerrainSupport.Height(layers, this[index], baseElevation, point);
        }

        public float SupportBottom(int index)
        {
            var layer = this[index];
            if (layer == null || !layer.HasShape())
                return baseElevation;
            float bottom = layer.height;
            layer.EnsurePolygons();
            for (int p = 0; p < layer.polygons.Count; p++)
            {
                var polygon = layer.polygons[p];
                if (polygon?.points == null)
                    continue;
                for (int i = 0; i < polygon.points.Count; i++)
                    bottom = Mathf.Min(bottom,
                        layer.SlabBottom(SupportHeight(index, polygon.points[i]), baseElevation));
            }
            return bottom;
        }

        public float LowerTop(int index, float baseElevation)
        {
            if (layers == null || index < 0 || index >= layers.Count)
                return baseElevation;
            var layer = layers[index];
            if (layer == null)
                return baseElevation;
            float top = baseElevation;
            foreach (var other in layers)
                if (other != null && !ReferenceEquals(other, layer) && other.height < layer.height &&
                    other.height > top)
                    top = other.height;
            return top;
        }

        public Bounds ComputeBounds()
        {
            bool has = false;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            if (layers == null)
                return bounds;
            foreach (var layer in layers)
            {
                if (layer == null)
                    continue;
                layer.EnsurePolygons();
                for (int p = 0; p < layer.polygons.Count; p++)
                {
                    var polygon = layer.polygons[p];
                    if (polygon?.points == null || polygon.points.Count == 0)
                        continue;
                    var rect = PolygonUtility.Bounds(polygon.points);
                    float bottom = Mathf.Min(baseElevation, layer.SlabBottom(baseElevation, baseElevation));
                    var min = new Vector3(rect.xMin, bottom, rect.yMin);
                    var max = new Vector3(rect.xMax, Mathf.Max(baseElevation, layer.height), rect.yMax);
                    if (!has)
                    {
                        bounds = new Bounds((min + max) * 0.5f, max - min);
                        has = true;
                    }
                    else
                    {
                        bounds.Encapsulate(min);
                        bounds.Encapsulate(max);
                    }
                }
            }
            return bounds;
        }
    }
}
