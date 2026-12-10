using System.Collections.Generic;
using Enforcement.LayeredTerrain;
using Unity.Mathematics;
using UnityEngine;

internal struct TerrainLayerData
{
    public ushort layerId;
    public float minY;
    public float maxY;
    public int polyStartIndex;
    public int polyCount;
}

internal sealed class TerrainNavSource
{
    public readonly List<TerrainLayerData> layers = new();
    public readonly List<List<Vector2>> polygons = new();
    public readonly float2 min;
    public readonly float2 max;
    public readonly float minY;

    public TerrainNavSource(LayeredTerrain terrain)
    {
        var definition = terrain.definition;
        float2 lower = new(float.PositiveInfinity);
        float2 upper = new(float.NegativeInfinity);
        float lowestY = terrain.transform.TransformPoint(0f, definition.BaseElevation, 0f).y;
        for (int i = 0; i < definition.Count; i++)
        {
            var layer = definition[i];
            var data = new TerrainLayerData
            {
                layerId = (ushort)i,
                polyStartIndex = polygons.Count
            };
            if (layer != null && layer.IsDrawable())
            {
                data.minY = terrain.transform.TransformPoint(0f, definition.SupportBottom(i), 0f).y;
                data.maxY = terrain.transform.TransformPoint(0f, layer.height, 0f).y;
                lowestY = math.min(lowestY, data.minY);
                if (data.maxY - data.minY >= 0.0001f)
                {
                    layer.EnsurePolygons();
                    for (int n = 0; n < layer.polygons.Count; n++)
                    {
                        var source = layer.polygons[n];
                        if (source?.points == null)
                            continue;
                        var points = new List<Vector2>(source.points);
                        PolygonUtility.Sanitize(points, 0.0005f);
                        for (int p = 0; p < points.Count; p++)
                        {
                            var point = terrain.transform.TransformPoint(points[p].x, layer.height, points[p].y);
                            var xz = new float2(point.x, point.z);
                            lower = math.min(lower, xz);
                            upper = math.max(upper, xz);
                            points[p] = new Vector2(point.x, point.z);
                        }
                        if (points.Count >= 3)
                        {
                            polygons.Add(points);
                            data.polyCount++;
                        }
                    }
                }
            }
            layers.Add(data);
        }

        min = math.all(math.isfinite(lower)) ? lower : float2.zero;
        max = math.all(math.isfinite(upper)) ? upper : float2.zero;
        minY = lowestY;
    }

    public bool BlocksLayer(int obstacle, int layer)
    {
        var upper = layers[obstacle];
        var lower = layers[layer];
        return upper.polyCount > 0 && upper.maxY > lower.maxY + 0.0001f &&
            upper.minY <= lower.maxY + 0.0001f;
    }
}
