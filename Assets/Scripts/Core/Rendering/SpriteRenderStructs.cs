using System;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;

[Flags]
public enum SpriteClipFlags
{
    Loop = 1,
    Directional = 2,
    MirrorLeft = 4
}

[Serializable]
public struct SpriteClip
{
    [Min(0)] public int textureSlice;
    [Min(1)] public int frameCount;
    [Min(0)] public float fps;
    public SpriteClipFlags flags;
    public Vector2 cellUVSize;
    public Vector2 baseUVOffset;
    [Min(1)] public int colsPerRow;
    [Min(0)] public int dirRowStride;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct SpriteInstanceData
{
    public const int Stride = 32;
    public float3 worldPos;
    public float scale;
    public float2 facingDir;
    public float stateStartTime;
    public uint packedMeta;

    public static uint Pack(ushort clip, float speed, byte flags)
    {
        uint speedByte = (uint)math.round(math.saturate(speed * 0.25f) * 255f);
        return clip | (speedByte << 16) | ((uint)flags << 24);
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct AnimClipMeta
{
    public const int Stride = 40;
    public uint textureSlice;
    public uint frameCount;
    public float fps;
    public uint flags;
    public float2 cellUVSize;
    public float2 baseUVOffset;
    public uint colsPerRow;
    public uint dirRowStride;
}
