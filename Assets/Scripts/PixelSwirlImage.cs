using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class PixelSwirlImage : BaseMeshEffect
{
    private Image image;

    protected override void OnEnable()
    {
        image = GetComponent<Image>();
        EnableSpriteUVChannel();
        base.OnEnable();
    }

    protected override void OnCanvasHierarchyChanged()
    {
        base.OnCanvasHierarchyChanged();
        if (isActiveAndEnabled)
            EnableSpriteUVChannel();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive())
            return;

        Sprite sprite = image.overrideSprite;
        if (sprite == null)
            return;

        Vector4 spriteUVRect = DataUtility.GetOuterUV(sprite);
        UIVertex vertex = default;

        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.uv1 = spriteUVRect;
            vertices.SetUIVertex(vertex, i);
        }
    }

    private void EnableSpriteUVChannel()
    {
        Canvas canvas = graphic.canvas;
        if (canvas != null)
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
    }
}
