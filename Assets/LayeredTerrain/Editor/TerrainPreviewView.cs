using System.Collections.Generic;
using Enforcement.LayeredTerrain;
using UnityEditor;
using UnityEngine;

namespace Enforcement.LayeredTerrain.EditorTools
{
    public sealed class TerrainPreviewView
    {
        public enum Navigation
        {
            Orbit,
            Scene
        }

        public PreviewCamera camera = new PreviewCamera();
        public Navigation navigation = Navigation.Orbit;

        private PreviewRenderUtility preview;
        private Material material;
        private Mesh groundMesh;
        private readonly List<Mesh> meshes = new();
        private readonly List<Color> meshColors = new();
        private bool framed;
        private bool geometryDirty = true;

        public void MarkDirty()
        {
            geometryDirty = true;
        }

        public void Dispose()
        {
            ClearGeometry();
            if (groundMesh)
                Object.DestroyImmediate(groundMesh);
            groundMesh = null;
            if (material)
                Object.DestroyImmediate(material);
            material = null;
            preview?.Cleanup();
            preview = null;
            geometryDirty = true;
        }

        public void Frame(LayeredTerrainDefinition definition)
        {
            if (definition == null)
                return;
            camera.Frame(definition.ComputeBounds());
            framed = true;
        }

        private void ClearGeometry()
        {
            foreach (var mesh in meshes)
                if (mesh)
                    Object.DestroyImmediate(mesh);
            meshes.Clear();
            meshColors.Clear();
        }

        private static Material CreateMaterial()
        {
            var shader = Shader.Find("Hidden/Internal-Colored");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
            mat.SetInt("_ZWrite", 1);
            mat.SetColor("_Color", Color.white);
            return mat;
        }

        private static readonly Vector3 LightDirection = new Vector3(-0.42f, -0.82f, -0.38f).normalized;

        private static Color ToDisplay(Color color)
        {
            return PlayerSettings.colorSpace == ColorSpace.Linear ? color.linear : color;
        }

        private static void ApplyShading(Mesh mesh, Color color)
        {
            var normals = mesh.normals;
            color = ToDisplay(color);
            var colors = new Color[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                float light = 0.42f + 0.58f * Mathf.Max(0f, Vector3.Dot(normals[i], -LightDirection));
                colors[i] = new Color(color.r * light, color.g * light, color.b * light, 1f);
            }
            mesh.colors = colors;
        }

        private void RebuildGeometry(LayeredTerrainDefinition definition)
        {
            ClearGeometry();
            if (groundMesh)
                Object.DestroyImmediate(groundMesh);
            groundMesh = null;
            geometryDirty = false;
            if (definition.Count == 0)
                return;
            for (int i = 0; i < definition.Count; i++)
            {
                var layer = definition[i];
                if (layer == null || !layer.IsDrawable())
                    continue;
                var mesh = TerrainMeshBuilder.CreateMesh(layer, definition.Layers, definition.BaseElevation, layer.name);
                if (mesh == null)
                    continue;
                meshes.Add(mesh);
                ApplyShading(mesh, layer.color);
            }
            float floor = definition.BaseElevation;
            var bounds = definition.ComputeBounds();
            var pad = new Vector3(bounds.size.x, 0f, bounds.size.z) * 1.5f + new Vector3(40f, 0f, 40f);
            var min = new Vector3(bounds.center.x - pad.x, floor - 0.01f, bounds.center.z - pad.z);
            var max = new Vector3(bounds.center.x + pad.x, floor - 0.01f, bounds.center.z + pad.z);
            groundMesh = new Mesh { name = "Preview Ground", hideFlags = HideFlags.HideAndDontSave };
            groundMesh.SetVertices(new List<Vector3>
            {
                new Vector3(min.x, floor - 0.01f, min.z), new Vector3(min.x, floor - 0.01f, max.z),
                new Vector3(max.x, floor - 0.01f, max.z), new Vector3(max.x, floor - 0.01f, min.z)
            });
            groundMesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            var groundColor = ToDisplay(new Color(0.19f, 0.21f, 0.2f, 1f));
            groundMesh.SetColors(new List<Color> { groundColor, groundColor, groundColor, groundColor });
            groundMesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            groundMesh.RecalculateBounds();
        }

        public void Draw(Rect rect, LayeredTerrainDefinition definition, EditorWindow window)
        {
            if (definition == null)
            {
                EditorGUI.LabelField(rect, "지형 정의를 선택하세요.", Centered());
                return;
            }
            if (!framed)
            {
                camera.Frame(definition.ComputeBounds());
                framed = true;
            }
            if (Event.current.type == EventType.Repaint && rect.width > 8f && rect.height > 8f)
            {
                ApplyFly(window);
                if (preview == null)
                {
                    preview = new PreviewRenderUtility();
                    preview.camera.clearFlags = CameraClearFlags.SolidColor;
                    preview.camera.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
                    material = CreateMaterial();
                }
                if (geometryDirty)
                    RebuildGeometry(definition);
                preview.BeginPreview(rect, GUIStyle.none);
                var eye = camera.Eye;
                var view = preview.camera;
                view.transform.position = eye;
                view.transform.rotation = Quaternion.LookRotation(camera.target - eye, Vector3.up);
                view.fieldOfView = camera.fieldOfView;
                view.nearClipPlane = Mathf.Max(0.05f, camera.distance * 0.01f);
                view.farClipPlane = camera.distance * 20f + 500f;
                if (groundMesh)
                    preview.DrawMesh(groundMesh, Matrix4x4.identity, material, 0);
                for (int i = 0; i < meshes.Count; i++)
                    preview.DrawMesh(meshes[i], Matrix4x4.identity, material, 0);
                view.Render();
                var texture = preview.EndPreview();
                GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
            }
            HandleInput(rect, definition, window);
            DrawOverlay(rect, definition);
        }

        public static void BuildTriangles(LayeredTerrainDefinition definition, List<PreviewTriangle> triangles)
        {
            triangles.Clear();
            if (definition == null || definition.Count == 0)
                return;
            float floor = definition.BaseElevation;
            var bounds = definition.ComputeBounds();
            var ground = new Color(0.19f, 0.21f, 0.2f);
            var pad = new Vector3(bounds.size.x, 0f, bounds.size.z) * 1.5f + new Vector3(40f, 0f, 40f);
            var center = new Vector3(bounds.center.x, floor, bounds.center.z);
            var min = center - pad;
            var max = center + pad;
            AddQuad(triangles, new Vector3(min.x, floor, min.z), new Vector3(max.x, floor, min.z),
                new Vector3(max.x, floor, max.z), new Vector3(min.x, floor, max.z), ground);

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            var uvs = new List<Vector2>();
            for (int i = 0; i < definition.Count; i++)
            {
                var layer = definition[i];
                if (layer == null || !layer.IsDrawable())
                    continue;
                vertices.Clear();
                normals.Clear();
                indices.Clear();
                uvs.Clear();
                if (!TerrainMeshBuilder.Build(layer, definition.Layers, definition.BaseElevation, vertices, normals, uvs, indices))
                    continue;
                var atlas = TerrainTextureAtlas.Get(layer.textures);
                for (int t = 0; t + 2 < indices.Count; t += 3)
                {
                    int a = indices[t];
                    int b = indices[t + 1];
                    int c = indices[t + 2];
                    triangles.Add(new PreviewTriangle
                    {
                        a = vertices[a],
                        b = vertices[b],
                        c = vertices[c],
                        normal = normals[a],
                        color = layer.color,
                        ua = uvs[a],
                        ub = uvs[b],
                        uc = uvs[c],
                        atlas = atlas
                    });
                }
            }
        }

        private static void AddQuad(List<PreviewTriangle> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Color color)
        {
            triangles.Add(new PreviewTriangle { a = a, b = c, c = b, normal = Vector3.up, color = color });
            triangles.Add(new PreviewTriangle { a = a, b = d, c = c, normal = Vector3.up, color = color });
        }

        private void HandleInput(Rect rect, LayeredTerrainDefinition definition, EditorWindow window)
        {
            var current = Event.current;
            if (current.type == EventType.MouseUp)
            {
                dragOrbit = false;
                dragLook = false;
                dragPan = false;
                dragZoom = false;
                held.Clear();
            }
            bool dragging = dragOrbit || dragLook || dragPan || dragZoom;
            if (!dragging && !rect.Contains(current.mousePosition))
                return;
            bool sceneMode = navigation == Navigation.Scene;

            switch (current.type)
            {
                case EventType.MouseDown:
                    if (current.button == 0 && (current.alt || !sceneMode))
                    {
                        dragOrbit = true;
                        current.Use();
                    }
                    else if (current.button == 1 && sceneMode)
                    {
                        if (current.alt)
                            dragZoom = true;
                        else
                            dragLook = true;
                        lastFlyTime = EditorApplication.timeSinceStartup;
                        current.Use();
                    }
                    else if (current.button == 2)
                    {
                        dragPan = true;
                        current.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (dragOrbit)
                    {
                        camera.yaw += current.delta.x * 0.4f;
                        camera.pitch = Mathf.Clamp(camera.pitch + current.delta.y * 0.4f, sceneMode ? 2f : 12f, 88f);
                        window.Repaint();
                        current.Use();
                    }
                    else if (dragLook)
                    {
                        var eye = camera.Eye;
                        camera.yaw += current.delta.x * 0.25f;
                        camera.pitch = Mathf.Clamp(camera.pitch + current.delta.y * 0.25f, -89f, 89f);
                        camera.target = eye + camera.Forward * camera.distance;
                        window.Repaint();
                        current.Use();
                    }
                    else if (dragZoom)
                    {
                        camera.distance = Mathf.Clamp(camera.distance * Mathf.Pow(1.012f, current.delta.y - current.delta.x),
                            0.5f, 5000f);
                        window.Repaint();
                        current.Use();
                    }
                    else if (dragPan)
                    {
                        float scale = 2f * camera.distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) /
                            Mathf.Max(1f, rect.height);
                        var forward = (camera.target - camera.Eye).normalized;
                        var right = Vector3.Cross(Vector3.up, forward).normalized;
                        var up = Vector3.Cross(forward, right);
                        camera.target += (-right * current.delta.x + up * current.delta.y) * scale;
                        window.Repaint();
                        current.Use();
                    }
                    break;
                case EventType.ScrollWheel:
                    if (dragLook)
                    {
                        flySpeed = Mathf.Clamp(flySpeed * Mathf.Pow(1.15f, -current.delta.y), 0.1f, 50f);
                    }
                    else if (!sceneMode)
                    {
                        camera.distance = Mathf.Clamp(camera.distance * (1f + current.delta.y * 0.06f), 0.5f, 5000f);
                    }
                    else
                    {
                        var forward = (camera.target - camera.Eye).normalized;
                        camera.target -= forward * (current.delta.y * 0.05f * camera.distance);
                    }
                    window.Repaint();
                    current.Use();
                    break;
                case EventType.KeyDown:
                    if (dragLook)
                    {
                        held.Add(current.keyCode);
                        window.Repaint();
                        current.Use();
                    }
                    else if (current.keyCode == KeyCode.F)
                    {
                        Frame(definition);
                        window.Repaint();
                        current.Use();
                    }
                    break;
                case EventType.KeyUp:
                    if (held.Remove(current.keyCode))
                        current.Use();
                    break;
            }
        }

        private void ApplyFly(EditorWindow window)
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - lastFlyTime), 0f, 0.1f);
            lastFlyTime = now;
            if (!dragLook || held.Count == 0)
                return;
            var forward = camera.Forward;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var move = Vector3.zero;
            if (held.Contains(KeyCode.W))
                move += forward;
            if (held.Contains(KeyCode.S))
                move -= forward;
            if (held.Contains(KeyCode.D))
                move += right;
            if (held.Contains(KeyCode.A))
                move -= right;
            if (held.Contains(KeyCode.E))
                move += Vector3.up;
            if (held.Contains(KeyCode.Q))
                move -= Vector3.up;
            if (move == Vector3.zero)
                return;
            bool fast = held.Contains(KeyCode.LeftShift) || held.Contains(KeyCode.RightShift);
            float speed = Mathf.Max(2f, camera.distance * 0.6f) * flySpeed * (fast ? 3f : 1f);
            camera.target += move.normalized * speed * dt;
            window.Repaint();
        }

        private readonly HashSet<KeyCode> held = new();
        private double lastFlyTime;
        private float flySpeed = 1f;
        private bool dragZoom;
        private bool dragOrbit;
        private bool dragLook;
        private bool dragPan;

        private void DrawOverlay(Rect rect, LayeredTerrainDefinition definition)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            var style = new GUIStyle(EditorStyles.miniLabel);
            style.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            style.normal.background = Texture2D.grayTexture;
            style.padding = new RectOffset(5, 5, 2, 2);
            var mode = navigation == Navigation.Orbit
                ? "Orbit: LMB 회전 / MMB 이동 / 휠 줌 / F 전체보기"
                : "Scene: RMB 시점 회전 + WASD/QE 이동(Shift 빠르게, 휠 속도) / MMB 이동 / 휠 앞뒤 / Alt+LMB 궤도 / Alt+RMB 줌 / F 전체보기";
            GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, 780f, 18f), mode, style);

            for (int i = 0; i < definition.Count; i++)
            {
                var layer = definition[i];
                if (layer == null || !layer.HasShape())
                    continue;
                layer.EnsurePolygons();
                var centroid = Vector2.zero;
                int count = 0;
                for (int n = 0; n < layer.polygons.Count; n++)
                {
                    var polygon = layer.polygons[n];
                    if (polygon?.points == null || polygon.points.Count < 3)
                        continue;
                    centroid += PolygonUtility.Centroid(polygon.points);
                    count++;
                }
                if (count == 0)
                    continue;
                centroid /= count;
                var world = new Vector3(centroid.x, layer.height, centroid.y);
                if (!TryProject(world, rect, out var screen))
                    continue;
                var chip = new GUIStyle(EditorStyles.miniLabel);
                chip.normal.textColor = Color.white;
                chip.normal.background = Texture2D.grayTexture;
                chip.padding = new RectOffset(4, 4, 1, 1);
                var label = $"{layer.name}  +{layer.height - definition.BaseElevation:0.##}m";
                GUI.Label(new Rect(screen.x - 50f, screen.y - 20f, 120f, 16f), label, chip);
                EditorGUI.DrawRect(new Rect(screen.x - 2f, screen.y, 4f, 4f), new Color(1f, 0.85f, 0.35f));
            }
        }

        private bool TryProject(Vector3 world, Rect rect, out Vector2 screen)
        {
            screen = Vector2.zero;
            var eye = camera.Eye;
            var forward = (camera.target - eye).normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var up = Vector3.Cross(forward, right);
            var offset = world - eye;
            float depth = Vector3.Dot(offset, forward);
            if (depth <= 0.01f)
                return false;
            float focal = 1f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = rect.width / Mathf.Max(1f, rect.height);
            float x = Vector3.Dot(offset, right) / depth * focal / aspect;
            float y = Vector3.Dot(offset, up) / depth * focal;
            screen = new Vector2(rect.x + (0.5f + x * 0.5f) * rect.width,
                rect.y + (0.5f - y * 0.5f) * rect.height);
            return true;
        }

        private static GUIStyle Centered()
        {
            return new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.gray }
            };
        }
    }
}
