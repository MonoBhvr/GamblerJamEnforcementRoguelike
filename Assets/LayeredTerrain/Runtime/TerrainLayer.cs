using System;
using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    [Serializable]
    public sealed class TerrainPolygon
    {
        public List<Vector2> points = new();

        public bool HasShape()
        {
            return points != null && points.Count >= 3 && Mathf.Abs(PolygonUtility.SignedAreaXZ(points)) > 1e-4f;
        }

        public TerrainPolygon Clone()
        {
            return new TerrainPolygon { points = new List<Vector2>(points ?? new List<Vector2>()) };
        }
    }

    [Serializable]
    public sealed class TerrainTextureSettings
    {
        public List<Sprite> sprites = new();
        public Vector2 tileSize = Vector2.one;
        public Vector2 offset = Vector2.zero;
        [Min(0)] public int seed;
        public bool flipVariation = true;
        public bool fitSidePanels;
        public bool usePanelTopColor;
        public bool smooth;
        [Range(0f, 1f)] public float alphaCutoff = 0.5f;

        public bool HasSprites
        {
            get
            {
                if (sprites == null)
                    return false;
                for (int i = 0; i < sprites.Count; i++)
                    if (sprites[i])
                        return true;
                return false;
            }
        }

        public Vector2 TileSize
        {
            get => new(Mathf.Max(0.01f, tileSize.x), Mathf.Max(0.01f, tileSize.y));
        }

        public TerrainTextureSettings Clone()
        {
            return new TerrainTextureSettings
            {
                sprites = sprites == null ? new List<Sprite>() : new List<Sprite>(sprites),
                tileSize = tileSize,
                offset = offset,
                seed = seed,
                flipVariation = flipVariation,
                fitSidePanels = fitSidePanels,
                usePanelTopColor = usePanelTopColor,
                smooth = smooth,
                alphaCutoff = alphaCutoff
            };
        }

        public int ContentHash()
        {
            unchecked
            {
                int hash = 17;
                if (sprites != null)
                    for (int i = 0; i < sprites.Count; i++)
                    {
                        var sprite = sprites[i];
                        hash = hash * 31 + (sprite ? sprite.GetInstanceID() : 0);
                        if (sprite && sprite.texture)
                            hash = hash * 31 + (int)sprite.texture.updateCount;
                        if (sprite)
                            hash = hash * 31 + sprite.textureRect.GetHashCode();
#if UNITY_EDITOR
                        if (sprite && sprite.texture)
                            hash = hash * 31 + sprite.texture.imageContentsHash.GetHashCode();
#endif
                    }
                hash = hash * 31 + tileSize.GetHashCode();
                hash = hash * 31 + offset.GetHashCode();
                hash = hash * 31 + seed;
                hash = hash * 31 + (flipVariation ? 1 : 0);
                hash = hash * 31 + (fitSidePanels ? 1 : 0);
                hash = hash * 31 + (usePanelTopColor ? 1 : 0);
                hash = hash * 31 + (smooth ? 1 : 0);
                hash = hash * 31 + alphaCutoff.GetHashCode();
                return hash;
            }
        }
    }

    [Serializable]
    public sealed class TerrainLayer
    {
        public string name = "Layer";
        public float height = 1f;
        [Min(0f)] public float thickness;
        public Color color = new Color(0.52f, 0.58f, 0.46f, 1f);
        public bool visible = true;
        public bool castShadows = true;
        public List<TerrainPolygon> polygons = new();
        [SerializeField, HideInInspector] public List<Vector2> points = new();
        public TerrainTextureSettings textures = new();

        public void EnsurePolygons()
        {
            polygons ??= new List<TerrainPolygon>();
            points ??= new List<Vector2>();
            if (polygons.Count == 0 && points.Count >= 3)
                polygons.Add(new TerrainPolygon { points = new List<Vector2>(points) });
            if (polygons.Count > 0)
                points.Clear();
            for (int i = 0; i < polygons.Count; i++)
                polygons[i] ??= new TerrainPolygon();
        }

        public TerrainPolygon AddPolygon(IEnumerable<Vector2> source = null)
        {
            EnsurePolygons();
            var polygon = new TerrainPolygon();
            if (source != null)
                polygon.points.AddRange(source);
            polygons.Add(polygon);
            return polygon;
        }

        public TerrainLayer Clone()
        {
            var copy = new TerrainLayer
            {
                name = name,
                height = height,
                thickness = thickness,
                color = color,
                visible = visible,
                castShadows = castShadows,
                textures = textures?.Clone() ?? new TerrainTextureSettings()
            };
            EnsurePolygons();
            for (int i = 0; i < polygons.Count; i++)
                copy.polygons.Add(polygons[i]?.Clone() ?? new TerrainPolygon());
            return copy;
        }

        public bool HasShape()
        {
            EnsurePolygons();
            for (int i = 0; i < polygons.Count; i++)
                if (polygons[i] != null && polygons[i].HasShape())
                    return true;
            return false;
        }

        public bool IsDrawable()
        {
            return visible && HasShape();
        }

        public float SlabBottom(float support, float baseElevation)
        {
            float bottom = thickness <= 0.001f ? support : Mathf.Max(support, height - thickness);
            return Mathf.Clamp(bottom, baseElevation, height);
        }

        public float TotalArea()
        {
            EnsurePolygons();
            float area = 0f;
            for (int i = 0; i < polygons.Count; i++)
                if (polygons[i]?.points != null)
                    area += Mathf.Abs(PolygonUtility.SignedAreaXZ(polygons[i].points));
            return area;
        }

        public int TotalPoints()
        {
            EnsurePolygons();
            int count = 0;
            for (int i = 0; i < polygons.Count; i++)
                if (polygons[i]?.points != null)
                    count += polygons[i].points.Count;
            return count;
        }

        public void Sanitize(float minDistance = 0.0005f)
        {
            EnsurePolygons();
            for (int i = 0; i < polygons.Count; i++)
            {
                var polygon = polygons[i];
                if (polygon == null)
                    continue;
                polygon.points ??= new List<Vector2>();
                PolygonUtility.Sanitize(polygon.points, minDistance);
            }
        }
    }
}
