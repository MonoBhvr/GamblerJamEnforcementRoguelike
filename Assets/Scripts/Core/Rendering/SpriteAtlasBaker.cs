using System;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

internal static class SpriteAtlasBaker
{
    public static Texture2DArray Bake(Texture2D[] sheets)
    {
        if (sheets == null || sheets.Length == 0 || !sheets[0])
            throw new ArgumentException("Assign at least one sprite sheet.", nameof(sheets));

        var first = sheets[0];
        foreach (var sheet in sheets)
            if (!sheet || sheet.width != first.width || sheet.height != first.height ||
                sheet.graphicsFormat != first.graphicsFormat || sheet.mipmapCount != 1)
                throw new ArgumentException("Sprite sheets must have the same size and format with mipmaps disabled.",
                    nameof(sheets));

        var atlas = new Texture2DArray(first.width, first.height, sheets.Length, first.graphicsFormat,
            TextureCreationFlags.None)
        {
            name = "Indirect Sprite Atlas",
            filterMode = first.filterMode,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        try
        {
            atlas.Apply(false, true);
            for (int i = 0; i < sheets.Length; i++)
                Graphics.CopyTexture(sheets[i], 0, 0, atlas, i, 0);
            return atlas;
        }
        catch
        {
            UnityEngine.Object.Destroy(atlas);
            throw;
        }
    }

    public static AnimClipMeta[] BakeClips(SpriteClip[] clips, int sliceCount)
    {
        if (clips == null || clips.Length == 0)
        {
            return new[]
            {
                new AnimClipMeta { frameCount = 1, cellUVSize = new float2(1f), colsPerRow = 1 }
            };
        }
        if (clips.Length > ushort.MaxValue + 1)
            throw new ArgumentException("The clip table exceeds the clip index range.", nameof(clips));

        var result = new AnimClipMeta[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            var clip = clips[i];
            int columns = math.max(1, clip.colsPerRow);
            int frames = math.max(1, clip.frameCount);
            bool directional = (clip.flags & SpriteClipFlags.Directional) != 0;
            int directions = directional ? 4 : 1;
            bool columnDirections = directional && clip.dirRowStride == 0;
            int cells = columnDirections ? frames * directions : frames;
            float2 cell = new(clip.cellUVSize.x, clip.cellUVSize.y);
            float2 offset = new(clip.baseUVOffset.x, clip.baseUVOffset.y);
            float2 end = offset + cell * new float2(math.min(columns, cells),
                1f + (cells - 1) / columns + (columnDirections ? 0f : (directions - 1f) * clip.dirRowStride));
            if ((uint)clip.textureSlice >= (uint)sliceCount || math.any(cell <= 0f) ||
                math.any(offset < 0f) || math.any(end > 1.00001f) || !math.all(math.isfinite(end)) ||
                !math.isfinite(clip.fps) || clip.dirRowStride < 0)
                throw new ArgumentException($"Sprite clip {i} has an invalid atlas region.", nameof(clips));

            result[i] = new AnimClipMeta
            {
                textureSlice = (uint)clip.textureSlice,
                frameCount = (uint)frames,
                fps = math.max(0f, clip.fps),
                flags = (uint)clip.flags,
                cellUVSize = cell,
                baseUVOffset = offset,
                colsPerRow = (uint)columns,
                dirRowStride = (uint)clip.dirRowStride
            };
        }
        return result;
    }
}
