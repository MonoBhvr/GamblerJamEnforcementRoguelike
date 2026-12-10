using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    public static class TerrainSupport
    {
        public static float Height(IReadOnlyList<TerrainLayer> layers, TerrainLayer target, float baseElevation,
            Vector2 point)
        {
            float support = baseElevation;
            if (layers == null || target == null)
                return support;
            for (int i = 0; i < layers.Count; i++)
            {
                var other = layers[i];
                if (other == null || ReferenceEquals(other, target) || !other.HasShape())
                    continue;
                if (other.height >= target.height - 0.0001f || other.height <= support)
                    continue;
                for (int p = 0; p < other.polygons.Count; p++)
                {
                    var polygon = other.polygons[p];
                    if (polygon != null && PolygonUtility.Contains(polygon.points, point))
                    {
                        support = other.height;
                        break;
                    }
                }
            }
            return support;
        }
    }
}
