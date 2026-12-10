using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Enforcement.PostProcessing
{
    public sealed class ScreenEdgeGlowFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader glowShader;

        private Material material;
        private GlowPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = glowShader ? CoreUtils.CreateEngineMaterial(glowShader) : null;
            pass = material ? new GlowPass(material) : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData;
            if (pass == null || !camera.postProcessEnabled || camera.renderType != CameraRenderType.Base)
                return;

            var glow = VolumeManager.instance.stack.GetComponent<ScreenEdgeGlow>();
            if (glow != null && glow.IsActive())
                renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        private sealed class GlowPass : ScriptableRenderPass
        {
            private static readonly int GlowParameters = Shader.PropertyToID("_EdgeGlowParameters");
            private static readonly int ScreenAspect = Shader.PropertyToID("_EdgeGlowAspect");
            private static readonly int EdgeColor = Shader.PropertyToID("_EdgeGlowOuterColor");
            private static readonly int InnerColor = Shader.PropertyToID("_EdgeGlowInnerColor");

            private readonly Material material;
            private readonly MaterialPropertyBlock properties = new();

            private sealed class PassData
            {
                internal Material material;
                internal MaterialPropertyBlock properties;
                internal Vector4 parameters;
                internal Vector4 aspect;
                internal Color edgeColor;
                internal Color innerColor;
            }

            internal GlowPass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var target = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                var glow = VolumeManager.instance.stack.GetComponent<ScreenEdgeGlow>();
                float shortSide = Mathf.Max(1, Mathf.Min(target.width, target.height));

                using var builder = graph.AddRasterRenderPass<PassData>("Screen Edge Glow", out var data);
                data.material = material;
                data.properties = properties;
                data.parameters = new Vector4(glow.thickness.value * 0.01f, glow.gradientWidth.value, glow.intensity.value, 0f);
                data.aspect = new Vector4(target.width / shortSide, target.height / shortSide, 0f, 0f);
                data.edgeColor = glow.edgeColor.value;
                data.innerColor = glow.innerColor.value;
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    var properties = data.properties;
                    properties.SetVector(GlowParameters, data.parameters);
                    properties.SetVector(ScreenAspect, data.aspect);
                    properties.SetVector(EdgeColor, data.edgeColor);
                    properties.SetVector(InnerColor, data.innerColor);
                    context.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, properties);
                });
            }
        }
    }
}
