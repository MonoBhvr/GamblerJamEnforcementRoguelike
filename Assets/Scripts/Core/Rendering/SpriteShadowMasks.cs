using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class SpriteShadowMasks
{
    private const int AlphaThreshold = 128;

    private readonly SpriteClip[] _clips;
    private readonly Texture2D[] _sheets;
    private readonly Dictionary<long, int[]> _masks = new();
    private readonly HashSet<long> _requested = new();
    private readonly List<(long key, int clip, int column, int row)> _queue = new();

    public SpriteShadowMasks(SpriteClip[] clips, Texture2D[] sheets)
    {
        _clips = clips;
        _sheets = sheets;
        if (clips == null)
            return;
        for (int clipIndex = 0; clipIndex < clips.Length; clipIndex++)
        {
            var clip = clips[clipIndex];
            int directions = (clip.flags & SpriteClipFlags.Directional) != 0 ? 4 : 1;
            for (int direction = 0; direction < directions; direction++)
                for (int frame = 0; frame < math.max(1, clip.frameCount); frame++)
                {
                    Locate(clip, frame, direction, out int column, out int row);
                    long key = Key(clipIndex, column, row);
                    if (_requested.Add(key))
                        _queue.Add((key, clipIndex, column, row));
                }
        }
    }

    private static long Key(int clipIndex, int column, int row) =>
        ((long)clipIndex << 40) | ((long)row << 20) | (long)column;

    private static void Locate(SpriteClip clip, int frame, int direction, out int column, out int row)
    {
        int columns = math.max(1, clip.colsPerRow);
        int cell = clip.dirRowStride == 0 ? frame + direction * math.max(1, clip.frameCount) : frame;
        column = cell % columns;
        row = cell / columns + direction * clip.dirRowStride;
    }

    public int readyCount => _masks.Count;

    public bool TryGet(int clipIndex, float stateStart, float speed, float2 facing, float time, float2 cameraRightXZ,
        float2 cameraForwardXZ, out int[] mask, out bool flip)
    {
        mask = null;
        flip = false;
        if (_clips == null || _sheets == null || (uint)clipIndex >= (uint)_clips.Length)
            return false;
        var clip = _clips[clipIndex];
        if ((uint)clip.textureSlice >= (uint)_sheets.Length || !_sheets[clip.textureSlice])
            return false;

        int direction = 0;
        if ((clip.flags & SpriteClipFlags.Directional) != 0)
        {
            float forward = math.dot(facing, cameraForwardXZ);
            float right = math.dot(facing, cameraRightXZ);
            if (math.abs(forward) >= math.abs(right))
                direction = forward > 0f ? 2 : 0;
            else if (right >= 0f)
                direction = 3;
            else
            {
                flip = (clip.flags & SpriteClipFlags.MirrorLeft) != 0;
                direction = flip ? 3 : 1;
            }
        }

        if ((clip.flags & SpriteClipFlags.FlipByFacing) != 0)
            flip = math.dot(facing, cameraRightXZ) < 0f;

        int frames = math.max(1, clip.frameCount);
        int raw = (int)math.floor(math.max(0f, time - stateStart) * speed * clip.fps);
        int frame = (clip.flags & SpriteClipFlags.Loop) != 0 ? raw % frames : math.min(raw, frames - 1);
        Locate(clip, frame, direction, out int column, out int row);
        long key = Key(clipIndex, column, row);
        if (_masks.TryGetValue(key, out mask))
            return mask.Length > 0;
        if (_requested.Add(key))
            _queue.Add((key, clipIndex, column, row));
        return false;
    }

    public void Process()
    {
        if (_queue.Count == 0 || !SystemInfo.supportsAsyncGPUReadback)
        {
            _queue.Clear();
            return;
        }

        foreach (var (key, clipIndex, column, row) in _queue)
        {
            var clip = _clips[clipIndex];
            if (_sheets == null || (uint)clip.textureSlice >= (uint)_sheets.Length || !_sheets[clip.textureSlice])
            {
                _masks[key] = System.Array.Empty<int>();
                continue;
            }
            var sheet = _sheets[clip.textureSlice];
            int x = Mathf.RoundToInt((clip.baseUVOffset.x + column * clip.cellUVSize.x) * sheet.width);
            int y = Mathf.RoundToInt((clip.baseUVOffset.y + row * clip.cellUVSize.y) * sheet.height);
            int width = Mathf.RoundToInt(clip.cellUVSize.x * sheet.width);
            int height = Mathf.RoundToInt(clip.cellUVSize.y * sheet.height);
            if (width <= 0 || height <= 0)
            {
                _masks[key] = System.Array.Empty<int>();
                continue;
            }

            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            Graphics.Blit(sheet, target, new Vector2((float)width / sheet.width, (float)height / sheet.height),
                new Vector2((float)x / sheet.width, (float)y / sheet.height));
            long captured = key;
            AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32, request =>
            {
                if (!request.hasError)
                    _masks[captured] = Pack(request.GetData<Color32>(), width, height);
                else
                    _masks[captured] = System.Array.Empty<int>();
                RenderTexture.ReleaseTemporary(target);
            });
        }
        _queue.Clear();
    }

    private static int[] Pack(NativeArray<Color32> pixels, int width, int height)
    {
        var mask = new int[2 + (pixels.Length + 31) / 32];
        bool any = false;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a < AlphaThreshold)
                continue;
            mask[2 + (i >> 5)] |= 1 << (i & 31);
            any = true;
        }
        mask[0] = width;
        mask[1] = height;
        return any ? mask : System.Array.Empty<int>();
    }
}
