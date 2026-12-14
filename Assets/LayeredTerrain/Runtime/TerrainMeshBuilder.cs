using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    public static class TerrainMeshBuilder
    {
        public static bool Build(TerrainLayer layer, IReadOnlyList<TerrainLayer> layers, float baseElevation,
            List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles,
            List<Vector3> topTriangles = null, List<float> topFloors = null)
        {
            if (layer == null || !layer.IsDrawable())
                return false;
            layer.EnsurePolygons();
            bool built = false;
            for (int p = 0; p < layer.polygons.Count; p++)
            {
                var polygon = layer.polygons[p];
                if (polygon == null || !polygon.HasShape())
                    continue;
                if (BuildPolygon(layer, polygon, layers, baseElevation, vertices, normals, uvs, triangles,
                        topTriangles, topFloors))
                    built = true;
            }
            return built;
        }

        private static bool BuildPolygon(TerrainLayer layer, TerrainPolygon source, IReadOnlyList<TerrainLayer> layers,
            float baseElevation, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
            List<int> triangles, List<Vector3> topTriangles, List<float> topFloors)
        {
            float top = layer.height;
            var polygon = new List<Vector2>(source.points);
            PolygonUtility.Sanitize(polygon, 0.0005f);
            if (polygon.Count < 3)
                return false;
            PolygonUtility.OrientClockwiseXZ(polygon);

            var indices = new List<int>();
            if (!PolygonUtility.Triangulate(polygon, indices) || indices.Count != (polygon.Count - 2) * 3)
            {
                indices.Clear();
                for (int i = 1; i < polygon.Count - 1; i++)
                {
                    indices.Add(0);
                    indices.Add(i + 1);
                    indices.Add(i);
                }
            }
            if (indices.Count < 3)
                return false;

            var bottoms = new float[polygon.Count];
            for (int i = 0; i < polygon.Count; i++)
            {
                float support = TerrainSupport.Height(layers, layer, baseElevation, polygon[i]);
                bottoms[i] = layer.SlabBottom(support, baseElevation);
            }
            if (top - Min(bottoms) < 1e-4f)
                return false;

            var tile = layer.textures?.TileSize ?? Vector2.one;
            var offset = layer.textures?.offset ?? Vector2.zero;
            int baseIndex = vertices.Count;
            for (int i = 0; i < polygon.Count; i++)
            {
                vertices.Add(new Vector3(polygon[i].x, top, polygon[i].y));
                normals.Add(Vector3.up);
                // A wall cap can sample the top-center texel instead of repeating the facade.
                uvs.Add(layer.textures?.usePanelTopColor == true
                    ? new Vector2(0.5f, 0.9999f)
                    : new Vector2(polygon[i].x / tile.x + offset.x, polygon[i].y / tile.y + offset.y));
            }
            for (int i = 0; i < indices.Count; i += 3)
            {
                int a = indices[i];
                int b = indices[i + 1];
                int c = indices[i + 2];
                if (topTriangles != null)
                {
                    topTriangles.Add(vertices[baseIndex + a]);
                    topTriangles.Add(vertices[baseIndex + b]);
                    topTriangles.Add(vertices[baseIndex + c]);
                }
                topFloors?.Add(Mathf.Min(bottoms[a], Mathf.Min(bottoms[b], bottoms[c])));
            }
            for (int i = 0; i < indices.Count; i++)
                triangles.Add(baseIndex + indices[i]);

            var cumulative = new float[polygon.Count];
            for (int i = 1; i < polygon.Count; i++)
                cumulative[i] = cumulative[i - 1] + (polygon[i] - polygon[i - 1]).magnitude;

            var cuts = new List<float>();
            for (int i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                var edge = b - a;
                float length = edge.magnitude;
                if (length < 1e-4f)
                    continue;
                var outward = new Vector3(-edge.y, 0f, edge.x) / length;
                // Fit whole panels to an edge before subdivision, so support cuts share the same UVs.
                bool fit = layer.textures != null && layer.textures.fitSidePanels;
                float startU = fit ? 0f : cumulative[i] / tile.x + offset.x;
                float repeats = fit ? Mathf.Max(1, Mathf.RoundToInt(length / tile.x)) : length / tile.x;
                cuts.Clear();
                cuts.Add(0f);
                cuts.Add(1f);
                CollectCuts(layers, layer, a, b, cuts);
                cuts.Sort();
                for (int c = 0; c < cuts.Count - 1; c++)
                {
                    float t0 = Mathf.Clamp01(cuts[c]);
                    float t1 = Mathf.Clamp01(cuts[c + 1]);
                    if (t1 - t0 < 1e-4f)
                        continue;
                    var start = Vector2.Lerp(a, b, t0);
                    var end = Vector2.Lerp(a, b, t1);
                    var middle = (start + end) * 0.5f;
                    float support = TerrainSupport.Height(layers, layer, baseElevation, middle);
                    float bottom = layer.SlabBottom(support, baseElevation);
                    if (top - bottom < 1e-4f)
                        continue;
                    float u0 = startU + repeats * t0;
                    float u1 = startU + repeats * t1;
                    float v1 = fit ? 1f : top / tile.y + offset.y;
                    float v0 = fit ? v1 - (top - bottom) / tile.y : bottom / tile.y + offset.y;
                    int vertex = vertices.Count;
                    vertices.Add(new Vector3(start.x, bottom, start.y));
                    vertices.Add(new Vector3(start.x, top, start.y));
                    vertices.Add(new Vector3(end.x, bottom, end.y));
                    vertices.Add(new Vector3(end.x, top, end.y));
                    uvs.Add(new Vector2(u0, v0));
                    uvs.Add(new Vector2(u0, v1));
                    uvs.Add(new Vector2(u1, v0));
                    uvs.Add(new Vector2(u1, v1));
                    for (int n = 0; n < 4; n++)
                        normals.Add(outward);
                    triangles.Add(vertex);
                    triangles.Add(vertex + 3);
                    triangles.Add(vertex + 1);
                    triangles.Add(vertex);
                    triangles.Add(vertex + 2);
                    triangles.Add(vertex + 3);
                }
            }
            return true;
        }

        private static void CollectCuts(IReadOnlyList<TerrainLayer> layers, TerrainLayer target, Vector2 a, Vector2 b,
            List<float> cuts)
        {
            if (layers == null || target == null)
                return;
            for (int i = 0; i < layers.Count; i++)
            {
                var lower = layers[i];
                if (lower == null || ReferenceEquals(lower, target) || !lower.HasShape() ||
                    lower.height > target.height - 0.0001f)
                    continue;
                lower.EnsurePolygons();
                for (int p = 0; p < lower.polygons.Count; p++)
                {
                    var polygon = lower.polygons[p];
                    if (polygon?.points == null)
                        continue;
                    for (int e = 0; e < polygon.points.Count; e++)
                    {
                        var c = polygon.points[e];
                        var d = polygon.points[(e + 1) % polygon.points.Count];
                        if (Crosses(a, b, c, d, out float t))
                            cuts.Add(t);
                    }
                }
            }
        }

        private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t)
        {
            t = 0f;
            var r = b - a;
            var s = d - c;
            float denominator = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(denominator) < 1e-8f)
                return false;
            var offset = c - a;
            float along = (offset.x * s.y - offset.y * s.x) / denominator;
            float across = (offset.x * r.y - offset.y * r.x) / denominator;
            if (along <= 1e-4f || along >= 1f - 1e-4f || across < -1e-4f || across > 1f + 1e-4f)
                return false;
            t = along;
            return true;
        }

        private static float Min(float[] values)
        {
            float result = float.MaxValue;
            for (int i = 0; i < values.Length; i++)
                result = Mathf.Min(result, values[i]);
            return result;
        }

        public static Mesh CreateMesh(TerrainLayer layer, IReadOnlyList<TerrainLayer> layers, float baseElevation,
            string meshName, List<Vector3> topTriangles = null, List<float> topFloors = null)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            if (!Build(layer, layers, baseElevation, vertices, normals, uvs, triangles, topTriangles, topFloors))
                return null;
            var mesh = new Mesh
            {
                name = meshName,
                hideFlags = HideFlags.DontSave
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static float TopArea(TerrainLayer layer)
        {
            return layer == null ? 0f : layer.TotalArea();
        }
    }
}
