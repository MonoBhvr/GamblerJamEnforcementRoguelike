using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    public sealed class TerrainTextureAtlas
    {
        private const int MinCell = 8;
        private const int MaxCell = 512;
        private static readonly Dictionary<int, TerrainTextureAtlas> Cache = new();
        private static readonly List<int> CacheOrder = new();

        public Texture2D texture;
        public Color32[] pixels;
        public int width;
        public int height;
        public int cell;
        public int columns;
        public int rows;
        public int count;
        public int seed;
        public bool flipVariation;
        public bool smooth;
        public float alphaCutoff = 0.5f;

        public static uint TileHash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 1973u + (uint)y * 9277u + (uint)seed * 26699u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                h *= 0x27d4eb2du;
                h ^= h >> 16;
                return h;
            }
        }

        public static TerrainTextureAtlas Get(TerrainTextureSettings settings)
        {
            if (settings == null || !settings.HasSprites)
                return null;
            int key = settings.ContentHash();
            if (Cache.TryGetValue(key, out var cached) && cached != null)
            {
                cached.alphaCutoff = settings.alphaCutoff;
                return cached;
            }
            var atlas = Build(settings);
            if (atlas == null)
                return null;
            if (CacheOrder.Count >= 8)
            {
                int oldest = CacheOrder[0];
                CacheOrder.RemoveAt(0);
                if (Cache.Remove(oldest, out var evicted) && evicted != null)
                    DestroyTexture(evicted.texture);
            }
            Cache[key] = atlas;
            CacheOrder.Add(key);
            return atlas;
        }

        public static void ClearCache()
        {
            for (int i = 0; i < CacheOrder.Count; i++)
                if (Cache.TryGetValue(CacheOrder[i], out var atlas) && atlas != null)
                    DestroyTexture(atlas.texture);
            Cache.Clear();
            CacheOrder.Clear();
        }

        private static void DestroyTexture(Object texture)
        {
            if (!texture)
                return;
            if (Application.isPlaying)
                Object.Destroy(texture);
            else
                Object.DestroyImmediate(texture);
        }

        private static TerrainTextureAtlas Build(TerrainTextureSettings settings)
        {
            var sources = new List<Sprite>();
            int maxSize = MinCell;
            for (int i = 0; i < settings.sprites.Count; i++)
            {
                var sprite = settings.sprites[i];
                if (!sprite || !sprite.texture)
                    continue;
                sources.Add(sprite);
                var rect = sprite.textureRect;
                maxSize = Mathf.Max(maxSize, Mathf.Max(Mathf.RoundToInt(rect.width), Mathf.RoundToInt(rect.height)));
            }
            if (sources.Count == 0)
                return null;

            int cell = Mathf.NextPowerOfTwo(Mathf.Clamp(maxSize, MinCell, MaxCell));
            int columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(sources.Count)));
            int rows = Mathf.Max(1, Mathf.CeilToInt((float)sources.Count / columns));
            int width = columns * cell;
            int height = rows * cell;
            var pixels = new Color32[width * height];
            var readable = new Dictionary<Texture, Color32[]>();
            bool complete = true;
            for (int i = 0; i < sources.Count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                if (!BlitSprite(sources[i], pixels, width, height, column * cell, row * cell, cell, readable))
                    complete = false;
            }
            if (!complete)
                Debug.LogWarning("LayeredTerrain: some sprites are not readable; those tiles are empty.");

            var atlas = new TerrainTextureAtlas
            {
                width = width,
                height = height,
                cell = cell,
                columns = columns,
                rows = rows,
                count = sources.Count,
                seed = Mathf.Max(0, settings.seed),
                flipVariation = settings.flipVariation,
                smooth = settings.smooth,
                alphaCutoff = settings.alphaCutoff,
                pixels = pixels,
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
                {
                    name = "Layered Terrain Atlas",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = settings.smooth ? FilterMode.Bilinear : FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                }
            };
            atlas.texture.SetPixels32(pixels);
            atlas.texture.Apply(false, false);
            return atlas;
        }

        private static bool BlitSprite(Sprite sprite, Color32[] target, int targetWidth, int targetHeight,
            int originX, int originY, int cell, Dictionary<Texture, Color32[]> readable)
        {
            var texture = sprite.texture;
            var rect = sprite.textureRect;
            if (rect.width < 1f || rect.height < 1f)
                return false;
            if (!readable.TryGetValue(texture, out var source))
            {
                source = ReadPixels(texture);
                readable[texture] = source;
            }
            int sourceWidth = texture.width;
            int sourceHeight = texture.height;
            if (source == null || source.Length < sourceWidth * sourceHeight)
                return false;
            int left = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, sourceWidth - 1);
            int bottom = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, sourceHeight - 1);
            int spriteWidth = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, sourceWidth - left);
            int spriteHeight = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, sourceHeight - bottom);
            for (int y = 0; y < cell; y++)
            {
                int sourceY = bottom + Mathf.Min(spriteHeight - 1, (y * spriteHeight) / cell);
                int row = (originY + y) * targetWidth + originX;
                for (int x = 0; x < cell; x++)
                {
                    int sourceX = left + Mathf.Min(spriteWidth - 1, (x * spriteWidth) / cell);
                    target[row + x] = source[sourceY * sourceWidth + sourceX];
                }
            }
            return true;
        }

        private static Color32[] ReadPixels(Texture texture)
        {
            var source = texture as Texture2D;
            if (!source)
                return null;
            if (source.isReadable)
                return source.GetPixels32();
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return null;
            var previous = RenderTexture.active;
            RenderTexture target = null;
            Texture2D copy = null;
            try
            {
                target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply(false, false);
                return copy.GetPixels32();
            }
            catch (System.Exception)
            {
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target)
                    RenderTexture.ReleaseTemporary(target);
                if (copy)
                {
                    if (Application.isPlaying)
                        Object.Destroy(copy);
                    else
                        Object.DestroyImmediate(copy);
                }
            }
        }

        public Color32 Sample(Vector2 uv, int seedOverride)
        {
            if (pixels == null || count <= 0 || columns <= 0)
                return new Color32(255, 255, 255, 255);
            int cx = Mathf.FloorToInt(uv.x);
            int cy = Mathf.FloorToInt(uv.y);
            float fx = uv.x - cx;
            float fy = uv.y - cy;
            uint hash = TileHash(cx, cy, seedOverride);
            int index = (int)(hash % (uint)count);
            int column = index % columns;
            int row = index / columns;
            if (flipVariation && (hash & 1u) != 0u)
                fx = 1f - fx;
            if (flipVariation && (hash & 2u) != 0u)
                fy = 1f - fy;
            int x = Mathf.Clamp(column * cell + Mathf.Clamp(Mathf.FloorToInt(fx * cell), 0, cell - 1), 0, width - 1);
            int y = Mathf.Clamp(row * cell + Mathf.Clamp(Mathf.FloorToInt(fy * cell), 0, cell - 1), 0, height - 1);
            return pixels[y * width + x];
        }
    }
}
