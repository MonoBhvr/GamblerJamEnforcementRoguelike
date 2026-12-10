using Unity.Mathematics;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class IndirectSpriteActor : MonoBehaviour
{
    public ushort clipIndex;
    [Min(0f)] public float scale = 1f;
    [Range(0f, 4f)] public float animSpeed = 1f;
    public Vector3 pivotOffset;
    public bool hitFlash;
    public bool tinted;
    public bool playerAccent;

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

    internal Vector3 ShadowPosition => transform.position + pivotOffset;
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
        return new SpriteInstanceData
        {
            worldPos = new float3(position.x, position.y, position.z),
            facingDir = _facing,
            scale = scale,
            stateStartTime = _stateStart,
            packedMeta = SpriteInstanceData.Pack(clipIndex, animSpeed,
                (byte)((hitFlash ? 1 : 0) | (tinted ? 2 : 0) | (playerAccent ? 4 : 0)))
        };
    }
}
