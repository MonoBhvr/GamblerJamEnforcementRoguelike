using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Enforcement.BlackHole
{
    public sealed class BlackHoleFeature : ScriptableRendererFeature
    {
        public Shader shader;
        private Material material;
        private BlackHolePass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = shader ? CoreUtils.CreateEngineMaterial(shader) : null;
            pass = material ? new BlackHolePass(material) : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData;
            if (pass == null || VoidBlackHole.Active.Count == 0 || camera.renderType != CameraRenderType.Base ||
                (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) ||
                camera.xr.enabled || camera.camera.cullingMask == 0)
                return;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            BlackHolePass.ReleaseMesh();
        }

        private sealed class BlackHolePass : ScriptableRenderPass
        {
            private static readonly Vector4 Fullscreen = new(1, 1, 0, 0);
            private static readonly Plane[] Planes = new Plane[6];
            private static readonly List<Entry> Entries = new();
            private static Mesh sphere;
            private readonly Material material;

            private struct Entry
            {
                internal VoidBlackHole hole;
                internal float pixels, distance;
                internal Vector2 screen;
            }

            private sealed class CopyData
            {
                internal TextureHandle source;
            }

            private sealed class DrawData
            {
                internal Material material;
                internal TextureHandle source;
                internal readonly List<MaterialPropertyBlock> blocks = new();
                internal readonly List<Matrix4x4> matrices = new();
            }

            internal BlackHolePass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents - 1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            internal static void ReleaseMesh()
            {
                if (sphere)
                    CoreUtils.Destroy(sphere);
                sphere = null;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var camera = frame.Get<UniversalCameraData>();
                var resources = frame.Get<UniversalResourceData>();
                var depth = resources.cameraDepthTexture;
                if (!depth.IsValid() || resources.isActiveTargetBackBuffer)
                    return;

                GeometryUtility.CalculateFrustumPlanes(camera.camera, Planes);
                Entries.Clear();
                var cameraPosition = camera.camera.transform.position;
                foreach (var hole in VoidBlackHole.Active)
                {
                    if (!hole || !GeometryUtility.TestPlanesAABB(Planes, hole.WorldBounds))
                        continue;
                    float pixels = ScreenRadius(camera.camera, hole);
                    if (pixels < 2f)
                        continue;
                    var screen = camera.camera.WorldToScreenPoint(hole.transform.position);
                    Entries.Add(new Entry
                    {
                        hole = hole,
                        pixels = pixels,
                        distance = (hole.transform.position - cameraPosition).sqrMagnitude,
                        screen = new Vector2(screen.x, screen.y)
                    });
                }
                if (Entries.Count == 0)
                    return;
                Entries.Sort(static (a, b) => b.distance.CompareTo(a.distance));

                var active = resources.activeColorTexture;
                var description = graph.GetTextureDesc(active);
                if (description.msaaSamples != MSAASamples.None)
                    return;
                if (description.colorFormat == GraphicsFormat.R16G16B16A16_SFloat &&
                    SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render))
                    description.colorFormat = GraphicsFormat.B10G11R11_UFloatPack32;
                description.name = "Black Hole Source";
                description.clearBuffer = false;
                description.discardBuffer = false;

                int first = 0;
                while (first < Entries.Count)
                {
                    int last = first + 1;
                    while (last < Entries.Count && !OverlapsGroup(first, last))
                        last++;
                    RecordGroup(graph, active, depth, description, first, last);
                    first = last;
                }
            }

            private static bool OverlapsGroup(int first, int index)
            {
                var candidate = Entries[index];
                for (int i = first; i < index; i++)
                {
                    float reach = (Entries[i].pixels + candidate.pixels) * 1.05f;
                    if ((Entries[i].screen - candidate.screen).sqrMagnitude < reach * reach)
                        return true;
                }
                return false;
            }

            private void RecordGroup(RenderGraph graph, TextureHandle active, TextureHandle depth,
                TextureDesc description, int first, int last)
            {
                var copy = graph.CreateTexture(description);

                using (var builder = graph.AddRasterRenderPass<CopyData>("Black Hole Copy", out var data))
                {
                    data.source = active;
                    builder.UseTexture(active);
                    builder.SetRenderAttachment(copy, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (CopyData p, RasterGraphContext context) =>
                    {
                        RTHandle source = p.source;
                        Blitter.BlitTexture(context.cmd, source, Fullscreen, 0, false);
                    });
                }

                using (var builder = graph.AddRasterRenderPass<DrawData>("Black Hole Draw", out var data))
                {
                    data.material = material;
                    data.source = copy;
                    data.blocks.Clear();
                    data.matrices.Clear();
                    for (int i = first; i < last; i++)
                    {
                        data.blocks.Add(Entries[i].hole.Bind(Entries[i].pixels, out var matrix));
                        data.matrices.Add(matrix);
                    }
                    builder.UseTexture(copy);
                    builder.UseTexture(depth);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderAttachment(active, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (DrawData p, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalTexture("_BlackHoleSource", p.source);
                        var mesh = GetSphere();
                        for (int i = 0; i < p.matrices.Count; i++)
                            context.cmd.DrawMesh(mesh, p.matrices[i], p.material, 0, 0, p.blocks[i]);
                    });
                }
            }

            private static float ScreenRadius(Camera camera, VoidBlackHole hole)
            {
                float radius = hole.SphereRadius;
                if (camera.orthographic)
                    return radius / camera.orthographicSize * camera.pixelHeight * 0.5f;
                float distance = Mathf.Max(Vector3.Distance(camera.transform.position, hole.transform.position), 1e-3f);
                float tan = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                return radius / (distance * tan) * camera.pixelHeight * 0.5f;
            }

            private static Mesh GetSphere()
            {
                if (sphere)
                    return sphere;

                const int longitude = 32;
                const int latitude = 20;
                var vertices = new Vector3[(longitude + 1) * (latitude + 1)];
                var triangles = new int[longitude * latitude * 6];
                for (int y = 0; y <= latitude; y++)
                {
                    float theta = Mathf.PI * y / latitude;
                    for (int x = 0; x <= longitude; x++)
                    {
                        float phi = 2f * Mathf.PI * x / longitude;
                        vertices[y * (longitude + 1) + x] = new Vector3(
                            Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                    }
                }

                int index = 0;
                for (int y = 0; y < latitude; y++)
                for (int x = 0; x < longitude; x++)
                {
                    int a = y * (longitude + 1) + x;
                    int b = a + longitude + 1;
                    triangles[index++] = a;
                    triangles[index++] = a + 1;
                    triangles[index++] = b;
                    triangles[index++] = a + 1;
                    triangles[index++] = b + 1;
                    triangles[index++] = b;
                }

                sphere = new Mesh { name = "Black Hole Sphere", hideFlags = HideFlags.HideAndDontSave };
                sphere.vertices = vertices;
                sphere.triangles = triangles;
                sphere.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
                return sphere;
            }
        }
    }
}
