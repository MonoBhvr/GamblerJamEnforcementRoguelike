using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Enforcement.PostProcessing
{
    [Serializable, VolumeComponentMenu("Post-processing/Screen Edge Glow")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class ScreenEdgeGlow : VolumeComponent, IPostProcessComponent
    {
        public ClampedFloatParameter intensity = new(0f, 0f, 4f);
        [InspectorName("Thickness (% of Shorter Side)")]
        public ClampedFloatParameter thickness = new(8f, 0f, 50f);
        public ClampedFloatParameter gradientWidth = new(1f, 0f, 1f);
        public ColorParameter edgeColor = new(new Color(0.25f, 0.65f, 1f), true, false, true);
        public ColorParameter innerColor = new(new Color(0.1f, 0.25f, 0.8f), true, false, true);

        public bool IsActive() => intensity.value > 0f && thickness.value > 0f;
    }
}
