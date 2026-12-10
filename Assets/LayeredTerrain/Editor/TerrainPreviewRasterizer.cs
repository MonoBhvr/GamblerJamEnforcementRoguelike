using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    public struct PreviewTriangle
    {
        public Vector3 a;
        public Vector3 b;
        public Vector3 c;
        public Vector3 normal;
        public Color color;
        public Vector2 ua;
        public Vector2 ub;
        public Vector2 uc;
        public TerrainTextureAtlas atlas;
    }

    public sealed class PreviewCamera
    {
        public Vector3 target;
        public float yaw = 45f;
        public float pitch = 32f;
        public float distance = 30f;
        public float fieldOfView = 42f;

        public Vector3 Forward
        {
            get
            {
                float yawRadians = yaw * Mathf.Deg2Rad;
                float pitchRadians = pitch * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(yawRadians) * Mathf.Cos(pitchRadians),
                    -Mathf.Sin(pitchRadians), Mathf.Cos(yawRadians) * Mathf.Cos(pitchRadians));
            }
        }

        public Vector3 Eye => target - Forward * distance;

        public PreviewCamera Clone()
        {
            return new PreviewCamera
            {
                target = target,
                yaw = yaw,
                pitch = pitch,
                distance = distance,
                fieldOfView = fieldOfView
            };
        }

        public void Frame(Bounds bounds, float padding = 1.15f)
        {
            target = bounds.center;
            float radius = Mathf.Max(1f, bounds.extents.magnitude);
            float halfFov = fieldOfView * 0.5f * Mathf.Deg2Rad;
            distance = radius / Mathf.Sin(halfFov) * padding;
            pitch = Mathf.Clamp(pitch, 12f, 82f);
        }
    }

    public static class TerrainPreviewRasterizer
    {
        private const int ShadowMapSize = 384;
        private static float[] depthBuffer;
        private static int[] faceBuffer;
        private static IReadOnlyList<PreviewTriangle> shadowSource;
        private static int shadowVersion = -1;
        private static ShadowMap shadowCache;
        private static readonly Vector3 LightDirection = new Vector3(-0.42f, -0.82f, -0.38f).normalized;
        private static readonly Color SkyTop = new Color(0.11f, 0.13f, 0.17f);
        private static readonly Color SkyBottom = new Color(0.22f, 0.24f, 0.27f);

        private readonly struct ViewVertex
        {
            public readonly Vector3 View;
            public readonly Vector3 World;

            public ViewVertex(Vector3 view, Vector3 world)
            {
                View = view;
                World = world;
            }
        }

        private struct ShadowMap
        {
            public Vector3 Right;
            public Vector3 Up;
            public Vector3 Direction;
            public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
            public float[] Depth;
            public bool Valid;

            public bool Occluded(Vector3 point, float bias)
            {
                if (!Valid || Depth == null)
                    return false;
                float x = (Vector3.Dot(point, Right) - MinX) / (MaxX - MinX);
                float y = (Vector3.Dot(point, Up) - MinY) / (MaxY - MinY);
                if (x < 0f || x >= 1f || y < 0f || y >= 1f)
                    return false;
                int column = Mathf.Clamp((int)(x * ShadowMapSize), 0, ShadowMapSize - 1);
                int row = Mathf.Clamp((int)(y * ShadowMapSize), 0, ShadowMapSize - 1);
                float stored = Depth[row * ShadowMapSize + column];
                if (float.IsPositiveInfinity(stored))
                    return false;
                return Vector3.Dot(point, Direction) > stored + bias;
            }
        }

        public static void Render(IReadOnlyList<PreviewTriangle> triangles, PreviewCamera camera,
            int width, int height, Color32[] pixels, Color32[] depthPixels = null, int geometryVersion = -1)
        {
            if (pixels == null || width <= 0 || height <= 0)
                return;
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / Mathf.Max(1, height - 1);
                Color sky = Color.Lerp(SkyTop, SkyBottom, t);
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = sky;
            }
            int size = width * height;
            if (depthBuffer == null || depthBuffer.Length != size)
            {
                depthBuffer = new float[size];
                faceBuffer = new int[size];
            }
            var depth = depthBuffer;
            var faces = faceBuffer;
            System.Array.Clear(faces, 0, size);
            for (int i = 0; i < size; i++)
                depth[i] = float.NegativeInfinity;

            ShadowMap shadow;
            if (geometryVersion >= 0 && ReferenceEquals(shadowSource, triangles) && shadowVersion == geometryVersion)
            {
                shadow = shadowCache;
            }
            else
            {
                shadow = BuildShadowMap(triangles);
                if (geometryVersion >= 0)
                {
                    shadowSource = triangles;
                    shadowVersion = geometryVersion;
                    shadowCache = shadow;
                }
            }
            float bias = shadow.Valid ? (shadow.MaxZ - shadow.MinZ) * 0.004f + 0.005f : 0f;

            var eye = camera.Eye;
            var forward = (camera.target - eye).normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var up = Vector3.Cross(forward, right);
            float focal = 1f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = (float)width / Mathf.Max(1, height);
            const float near = 0.05f;

            var polygon = new List<ViewVertex>(6);
            var clipped = new List<ViewVertex>(8);
            var screen = new List<Vector3>(8);
            var world = new List<Vector3>(8);
            for (int i = 0; i < triangles.Count; i++)
            {
                var triangle = triangles[i];
                polygon.Clear();
                polygon.Add(new ViewVertex(ToView(triangle.a, eye, right, up, forward), triangle.a));
                polygon.Add(new ViewVertex(ToView(triangle.b, eye, right, up, forward), triangle.b));
                polygon.Add(new ViewVertex(ToView(triangle.c, eye, right, up, forward), triangle.c));
                ClipNear(polygon, clipped, near);
                if (clipped.Count < 3)
                    continue;

                screen.Clear();
                world.Clear();
                for (int v = 0; v < clipped.Count; v++)
                {
                    var point = clipped[v].View;
                    float invZ = 1f / point.z;
                    screen.Add(new Vector3((0.5f + point.x * invZ * focal / aspect * 0.5f) * width,
                        (0.5f - point.y * invZ * focal * 0.5f) * height, invZ));
                    world.Add(clipped[v].World);
                }

                var normal = triangle.normal.sqrMagnitude > 1e-6f ? triangle.normal.normalized : Vector3.up;
                var viewDirection = (eye - triangle.a).normalized;
                if (Vector3.Dot(normal, viewDirection) < 0f)
                    normal = -normal;
                float diffuse = Mathf.Max(0f, Vector3.Dot(normal, -LightDirection));
                float light = 0.2f + 0.8f * diffuse;
                var color = triangle.color * light;
                color.a = 1f;
                bool receivesShadow = diffuse > 0.01f && shadow.Valid;
                int face = FaceId(triangle.color, normal);
                for (int v = 1; v < screen.Count - 1; v++)
                    RasterTriangle(screen[0], screen[v], screen[v + 1], world[0], world[v], world[v + 1],
                        triangle.ua, triangle.ub, triangle.uc, triangle.atlas, color, receivesShadow, shadow,
                        bias, face, width, height, pixels, depth, faces);
            }
            DrawOutlines(pixels, faces, width, height);

            if (depthPixels != null)
            {
                for (int i = 0; i < depth.Length && i < depthPixels.Length; i++)
                {
                    float value = float.IsNegativeInfinity(depth[i]) ? 0f : Mathf.Clamp01(depth[i]);
                    byte b = (byte)(value * 255f);
                    depthPixels[i] = new Color32(b, b, b, 255);
                }
            }
        }

        private static ShadowMap BuildShadowMap(IReadOnlyList<PreviewTriangle> triangles)
        {
            var shadow = new ShadowMap
            {
                Direction = LightDirection,
                Depth = new float[ShadowMapSize * ShadowMapSize]
            };
            if (triangles == null || triangles.Count == 0)
                return shadow;
            shadow.Right = Vector3.Cross(Vector3.up, LightDirection).normalized;
            shadow.Up = Vector3.Cross(LightDirection, shadow.Right).normalized;
            if (shadow.Right.sqrMagnitude < 1e-6f || shadow.Up.sqrMagnitude < 1e-6f)
                return shadow;

            shadow.MinX = shadow.MinY = shadow.MinZ = float.MaxValue;
            shadow.MaxX = shadow.MaxY = shadow.MaxZ = float.MinValue;
            foreach (var triangle in triangles)
            {
                Track(ref shadow, triangle.a);
                Track(ref shadow, triangle.b);
                Track(ref shadow, triangle.c);
            }
            if (shadow.MaxX - shadow.MinX < 1e-5f || shadow.MaxY - shadow.MinY < 1e-5f)
                return shadow;

            for (int i = 0; i < shadow.Depth.Length; i++)
                shadow.Depth[i] = float.PositiveInfinity;

            foreach (var triangle in triangles)
            {
                var a = ShadowVertex(shadow, triangle.a);
                var b = ShadowVertex(shadow, triangle.b);
                var c = ShadowVertex(shadow, triangle.c);
                RasterShadow(a, b, c, shadow.Depth);
            }
            shadow.Valid = true;
            return shadow;
        }

        private static void Track(ref ShadowMap shadow, Vector3 point)
        {
            float x = Vector3.Dot(point, shadow.Right);
            float y = Vector3.Dot(point, shadow.Up);
            float z = Vector3.Dot(point, shadow.Direction);
            shadow.MinX = Mathf.Min(shadow.MinX, x);
            shadow.MaxX = Mathf.Max(shadow.MaxX, x);
            shadow.MinY = Mathf.Min(shadow.MinY, y);
            shadow.MaxY = Mathf.Max(shadow.MaxY, y);
            shadow.MinZ = Mathf.Min(shadow.MinZ, z);
            shadow.MaxZ = Mathf.Max(shadow.MaxZ, z);
        }

        private static Vector3 ShadowVertex(ShadowMap shadow, Vector3 point)
        {
            float x = (Vector3.Dot(point, shadow.Right) - shadow.MinX) / (shadow.MaxX - shadow.MinX);
            float y = (Vector3.Dot(point, shadow.Up) - shadow.MinY) / (shadow.MaxY - shadow.MinY);
            return new Vector3(x * ShadowMapSize, y * ShadowMapSize, Vector3.Dot(point, shadow.Direction));
        }

        private static void RasterShadow(Vector3 p0, Vector3 p1, Vector3 p2, float[] depth)
        {
            float area = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(area) < 1e-6f)
                return;
            float invArea = 1f / area;
            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))), 0, ShadowMapSize - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))), 0, ShadowMapSize - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))), 0, ShadowMapSize - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))), 0, ShadowMapSize - 1);
            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                int row = y * ShadowMapSize;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    float w0 = ((p1.x - px) * (p2.y - py) - (p2.x - px) * (p1.y - py)) * invArea;
                    if (w0 < 0f)
                        continue;
                    float w1 = ((p2.x - px) * (p0.y - py) - (p0.x - px) * (p2.y - py)) * invArea;
                    if (w1 < 0f)
                        continue;
                    float w2 = 1f - w0 - w1;
                    if (w2 < 0f)
                        continue;
                    float value = w0 * p0.z + w1 * p1.z + w2 * p2.z;
                    int index = row + x;
                    if (value < depth[index])
                        depth[index] = value;
                }
            }
        }

        private static Vector3 ToView(Vector3 point, Vector3 eye, Vector3 right, Vector3 up, Vector3 forward)
        {
            var offset = point - eye;
            return new Vector3(Vector3.Dot(offset, right), Vector3.Dot(offset, up), Vector3.Dot(offset, forward));
        }

        private static void ClipNear(List<ViewVertex> input, List<ViewVertex> output, float near)
        {
            output.Clear();
            for (int i = 0; i < input.Count; i++)
            {
                var a = input[i];
                var b = input[(i + 1) % input.Count];
                bool aInside = a.View.z >= near;
                bool bInside = b.View.z >= near;
                if (aInside)
                    output.Add(a);
                if (aInside != bInside)
                {
                    float t = (near - a.View.z) / (b.View.z - a.View.z);
                    output.Add(new ViewVertex(Vector3.Lerp(a.View, b.View, t), Vector3.Lerp(a.World, b.World, t)));
                }
            }
        }

        private static int FaceId(Color color, Vector3 normal)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(color.r * 63f), 0, 63);
            int g = Mathf.Clamp(Mathf.RoundToInt(color.g * 63f), 0, 63);
            int b = Mathf.Clamp(Mathf.RoundToInt(color.b * 63f), 0, 63);
            int x = Mathf.Clamp(Mathf.RoundToInt((normal.x + 1f) * 15f), 0, 31);
            int y = Mathf.Clamp(Mathf.RoundToInt((normal.y + 1f) * 15f), 0, 31);
            int z = Mathf.Clamp(Mathf.RoundToInt((normal.z + 1f) * 15f), 0, 31);
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + r;
                hash = hash * 31 + g;
                hash = hash * 31 + b;
                hash = hash * 31 + x;
                hash = hash * 31 + y;
                hash = hash * 31 + z;
                return hash | 1;
            }
        }

        private static void DrawOutlines(Color32[] pixels, int[] faces, int width, int height)
        {
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    int index = row + x;
                    int face = faces[index];
                    if (face == 0)
                        continue;
                    bool edge = false;
                    if (x > 0 && y > 0 && x < width - 1 && y < height - 1)
                    {
                        int left = faces[index - 1];
                        int rightIndex = faces[index + 1];
                        int down = faces[index - width];
                        int upIndex = faces[index + width];
                        edge = (left != 0 && left != face) || (rightIndex != 0 && rightIndex != face) ||
                            (down != 0 && down != face) || (upIndex != 0 && upIndex != face);
                    }
                    if (!edge)
                        continue;
                    var color = (Color)pixels[index] * 0.7f;
                    color.a = 1f;
                    pixels[index] = color;
                }
            }
        }

        private static void RasterTriangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 w0p, Vector3 w1p,
            Vector3 w2p, Vector2 uv0, Vector2 uv1, Vector2 uv2, TerrainTextureAtlas atlas, Color color,
            bool receivesShadow, ShadowMap shadow, float bias, int face, int width, int height,
            Color32[] pixels, float[] depth, int[] faces)
        {
            float area = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(area) < 1e-6f)
                return;
            float invArea = 1f / area;
            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))), 0, width - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))), 0, width - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))), 0, height - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))), 0, height - 1);
            var lit = (Color32)color;
            var shaded = (Color32)(color * 0.45f);
            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                int row = y * width;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    float b0 = ((p1.x - px) * (p2.y - py) - (p2.x - px) * (p1.y - py)) * invArea;
                    if (b0 < 0f)
                        continue;
                    float b1 = ((p2.x - px) * (p0.y - py) - (p0.x - px) * (p2.y - py)) * invArea;
                    if (b1 < 0f)
                        continue;
                    float b2 = 1f - b0 - b1;
                    if (b2 < 0f)
                        continue;
                    float value = b0 * p0.z + b1 * p1.z + b2 * p2.z;
                    int index = row + x;
                    if (value <= depth[index])
                        continue;
                    Color32 surface = lit;
                    Color32 shadowed = shaded;
                    if (atlas != null)
                    {
                        float perspective = value <= 1e-8f ? 0f : 1f / value;
                        var uv = (uv0 * (b0 * p0.z) + uv1 * (b1 * p1.z) + uv2 * (b2 * p2.z)) * perspective;
                        var texel = atlas.Sample(uv, atlas.seed);
                        if (texel.a < atlas.alphaCutoff * 255f)
                            continue;
                        surface = new Color32((byte)(texel.r * color.r), (byte)(texel.g * color.g),
                            (byte)(texel.b * color.b), 255);
                        shadowed = new Color32((byte)(surface.r * 0.45f), (byte)(surface.g * 0.45f),
                            (byte)(surface.b * 0.45f), 255);
                    }
                    depth[index] = value;
                    faces[index] = face;
                    if (!receivesShadow)
                    {
                        pixels[index] = surface;
                        continue;
                    }
                    float weight = b0 * p0.z + b1 * p1.z + b2 * p2.z;
                    float invWeight = weight <= 1e-8f ? 0f : 1f / weight;
                    var worldPoint = (w0p * b0 * p0.z + w1p * b1 * p1.z + w2p * b2 * p2.z) * invWeight;
                    pixels[index] = shadow.Occluded(worldPoint, bias) ? shadowed : surface;
                }
            }
        }
    }
}
