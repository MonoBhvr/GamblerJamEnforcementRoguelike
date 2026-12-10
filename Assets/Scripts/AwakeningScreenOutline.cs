using Enforcement.PostProcessing;
using UnityEngine;
using UnityEngine.UI;

public sealed class AwakeningScreenOutline : Graphic
{
    private const int GradientSteps = 8;
    private const int Corners = 4;

    private ScreenEdgeGlow _settings;
    private float _strength;

    public void SetPulse(ScreenEdgeGlow settings, float strength)
    {
        _settings = settings;
        _strength = strength;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        if (_settings == null || _strength <= 0f)
            return;

        Rect rect = rectTransform.rect;
        float thickness = Mathf.Min(rect.width, rect.height) * _settings.thickness.value * 0.01f;
        if (thickness <= 0f)
            return;

        float gradient = Mathf.Max(_settings.gradientWidth.value, 1f / GradientSteps);
        float opacity = _strength * (1f - Mathf.Exp(-_settings.intensity.value));
        float solidWidth = 1f - gradient;
        for (int ring = 0; ring <= GradientSteps; ring++)
        {
            float fraction = ring / (float)GradientSteps;
            float inset = thickness * fraction;
            float falloff = 1f - Mathf.SmoothStep(0f, 1f, (fraction - solidWidth) / gradient);
            Color tint = Color.Lerp(_settings.edgeColor.value, _settings.innerColor.value, fraction);
            tint.a *= falloff * opacity;

            vertices.AddVert(new Vector3(rect.xMin + inset, rect.yMin + inset), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMin + inset, rect.yMax - inset), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMax - inset, rect.yMax - inset), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMax - inset, rect.yMin + inset), tint, Vector2.zero);
        }

        for (int ring = 0; ring < GradientSteps; ring++)
        {
            int first = ring * Corners;
            for (int corner = 0; corner < Corners; corner++)
            {
                int start = first + corner;
                int end = first + (corner + 1) % Corners;
                vertices.AddTriangle(start, end, end + Corners);
                vertices.AddTriangle(start, end + Corners, start + Corners);
            }
        }
    }
}
