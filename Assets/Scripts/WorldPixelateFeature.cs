using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Enforcement.PostProcessing
{
    public sealed class WorldPixelateFeature : ScriptableRendererFeature
    {
        public enum SampleFilter
        {
            Point,
            Feature
        }

        [SerializeField] private Shader pixelateShader;
        [SerializeField, Min(64)] private int targetHeight = 270;
        [SerializeField, Range(0.05f, 0.5f)] private float featureBias = 0.15f;
        [SerializeField] private SampleFilter filter = SampleFilter.Point;

        private Material material;
        private PixelatePass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = pixelateShader ? CoreUtils.CreateEngineMaterial(pixelateShader) : null;
            pass = material ? new PixelatePass(material) : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData;
            if (pass == null || camera.renderType != CameraRenderType.Base ||
                camera.cameraType != CameraType.Game || camera.xr.enabled || camera.camera.cullingMask == 0)
                return;
            if (!SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Render))
                return;

            pass.Configure(targetHeight, filter, featureBias, camera.camera);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        private sealed class PixelatePass : ScriptableRenderPass
        {
            private static readonly int Parameters = Shader.PropertyToID("_WorldPixelateParams");
            private static readonly int Offset = Shader.PropertyToID("_WorldPixelateOffset");
            private static readonly Vector4 Fullscreen = new(1, 1, 0, 0);

            private readonly Material material;
            private int targetHeight;
            private SampleFilter filter;
            private float featureBias;
            private Vector3 cameraPosition;
            private Vector3 cameraRight;
            private Vector3 cameraUp;
            private bool orthographic;
            private float projectionScale;
            private float focusDistance;

            private sealed class PassData
            {
                internal Material material;
                internal TextureHandle source;
                internal Vector4 parameters;
                internal Vector4 offset;
                internal int pass;
            }

            internal PixelatePass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents + 1;
            }

            internal void Configure(int targetHeight, SampleFilter filter, float featureBias, Camera camera)
            {
                var transform = camera.transform;
                cameraPosition = transform.position;
                cameraRight = transform.right;
                cameraUp = transform.up;
                orthographic = camera.orthographic;
                projectionScale = orthographic ? camera.orthographicSize : Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                var player = PlayerManager.Instance;
                focusDistance = player ? Mathf.Max(Vector3.Dot(player.transform.position - cameraPosition, transform.forward), 0.1f) : 10f;
                this.targetHeight = targetHeight;
                this.filter = filter;
                this.featureBias = featureBias;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                    return;

                var color = resources.activeColorTexture;
                var depth = resources.activeDepthTexture;
                var description = graph.GetTextureDesc(color);
                if (!depth.IsValid() || description.msaaSamples != MSAASamples.None)
                    return;

                int fixedHeight = FixedResolutionViewport.ActiveReferenceHeight;
                int size = Mathf.RoundToInt(description.height / (float)Mathf.Max(fixedHeight > 0 ? fixedHeight : targetHeight, 1));
                if (size < 2)
                    return;

                var world = graph.CreateTexture(new TextureDesc(description.width, description.height)
                {
                    name = "World Pixelate Source",
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    clearBuffer = true,
                    clearColor = Color.clear
                });
                float pixelsPerUnit = description.height * 0.5f / (orthographic ? projectionScale : projectionScale * focusDistance);
                double shiftX = Vector3.Dot(cameraPosition, cameraRight) * (double)pixelsPerUnit;
                double shiftY = Vector3.Dot(cameraPosition, cameraUp) * (double)pixelsPerUnit;
                if (SystemInfo.graphicsUVStartsAtTop)
                    shiftY = -shiftY;
                int offsetX = (int)(((shiftX % size) + size) % size);
                int offsetY = (int)(((shiftY % size) + size) % size);
                var parameters = new Vector4(size, (float)(int)filter, featureBias, 0f);
                var offset = new Vector4(offsetX, offsetY, 0f, 0f);

                AddBlit(graph, "World Pixelate Capture", color, world, depth, parameters, offset, 0, false);
                AddBlit(graph, "World Pixelate Resolve", world, color, depth, parameters, offset, 1, true);
            }

            private void AddBlit(RenderGraph graph, string name, TextureHandle source, TextureHandle target,
                TextureHandle depth, Vector4 parameters, Vector4 offset, int passIndex, bool preserveTarget)
            {
                using var builder = graph.AddRasterRenderPass<PassData>(name, out var data);
                data.material = material;
                data.source = source;
                data.parameters = parameters;
                data.offset = offset;
                data.pass = passIndex;
                builder.UseTexture(source);
                builder.SetRenderAttachment(target, 0, preserveTarget ? AccessFlags.ReadWrite : AccessFlags.Write);
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(Parameters, data.parameters);
                    context.cmd.SetGlobalVector(Offset, data.offset);
                    Blitter.BlitTexture(context.cmd, data.source, Fullscreen, data.material, data.pass);
                });
            }
        }
    }
}
