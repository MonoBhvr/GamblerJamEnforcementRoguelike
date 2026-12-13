using Unity.Mathematics;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class IndirectSpriteActor : MonoBehaviour
{
    public ushort clipIndex;
    [Min(0f)] public float scale = 1f;
    [Range(0f, 4f)] public float animSpeed = 1f;
    public Vector3 pivotOffset;
    [HideInInspector] public float verticalOffset;
    public bool hitFlash;
    public bool tinted;
    public bool playerAccent;

    [HideInInspector] public Color overlayColor = Color.white;
    [HideInInspector] public float overlayStrength;

    public struct Ghost
    {
        public Vector3 position;
        public float2 facing;
        public ushort clip;
        public float scale;
        public float frozenElapsed;
        public float spawnTime;
        public float life;
        public Color color;
    }

    public readonly System.Collections.Generic.List<Ghost> ghosts = new();

    private float2 _facing = new(0f, -1f);
    private Vector3 _previous;
    private float _stateStart;
    private ushort _currentClip;

    private void OnEnable()
    {
        _previous = transform.position;
        _stateStart = Time.time;
        _currentClip = clipIndex;
    }

    public void Play(ushort clip)
    {
        clipIndex = clip;
        _currentClip = clip;
        _stateStart = Time.time;
    }

    private bool _facingOverride;

    public void SetFacing(Vector3 direction)
    {
        var f = new float2(direction.x, direction.z);
        if (math.lengthsq(f) <= 1e-6f) return;
        _facing = math.normalize(f);
        _facingOverride = true;
    }

    public void SpawnGhost(float time, float life, Color color)
    {
        Vector3 position = transform.position + pivotOffset;
        position.y += verticalOffset;
        ghosts.Add(new Ghost
        {
            position = position,
            facing = _facing,
            clip = clipIndex,
            scale = scale,
            frozenElapsed = Mathf.Max(0f, time - _stateStart) * animSpeed,
            spawnTime = time,
            life = life,
            color = color
        });
    }

    internal SpriteInstanceData SampleGhost(in Ghost ghost, float time)
    {
        float age = Mathf.Clamp01((time - ghost.spawnTime) / Mathf.Max(0.0001f, ghost.life));
        float fade = 1f - age;
        float alpha = 0.75f * fade * fade;
        return new SpriteInstanceData
        {
            worldPos = new float3(ghost.position.x, ghost.position.y, ghost.position.z),
            facingDir = ghost.facing,
            scale = ghost.scale,
            stateStartTime = time - ghost.frozenElapsed,
            packedMeta = SpriteInstanceData.Pack(ghost.clip, 1f, 8),
            color = SpriteInstanceData.PackColor(ghost.color, alpha)
        };
    }

    internal float AnimationScale { get; set; } = 1f;
    internal float RenderScale => scale * AnimationScale;
    internal Vector3 ShadowPosition => transform.position + pivotOffset + new Vector3(0f, verticalOffset, 0f);
    internal float2 Facing => _facing;
    internal float StateStart => _stateStart;

    internal SpriteInstanceData Sample(float time, float deltaTime)
    {
        var position = transform.position;
        var displacement = position - _previous;
        float2 velocity = new float2(displacement.x, displacement.z) / math.max(0.0001f, deltaTime);
        if (!_facingOverride && math.lengthsq(velocity) > 1e-4f)
            _facing = math.normalize(velocity);
        _previous = position;
        if (_currentClip != clipIndex)
        {
            _currentClip = clipIndex;
            _stateStart = time;
        }

        position += pivotOffset;
        position.y += verticalOffset;
        return new SpriteInstanceData
        {
            worldPos = new float3(position.x, position.y, position.z),
            facingDir = _facing,
            scale = RenderScale,
            stateStartTime = _stateStart,
            packedMeta = SpriteInstanceData.Pack(clipIndex, animSpeed,
                (byte)((hitFlash ? 1 : 0) | (tinted ? 2 : 0) | (playerAccent ? 4 : 0) |
                       (overlayStrength > 0.001f ? 8 : 0))),
            color = SpriteInstanceData.PackColor(overlayColor, overlayStrength)
        };
    }
}
