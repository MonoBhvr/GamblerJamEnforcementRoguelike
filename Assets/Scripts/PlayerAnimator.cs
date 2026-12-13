using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(IndirectSpriteActor))]
public sealed class PlayerAnimator : MonoBehaviour
{
    public ushort walkClip;
    public float bobAmplitude;
    public float bobSpeed = 3f;

    private PlayerManager _player;
    private IndirectSpriteActor _sprite;
    private const float StillDelay = 0.12f;

    private bool _still = true;
    private float _stillSince = -1f;
    private int _appliedClip = -1;

    private const float GhostInterval = 0.03f;
    private const float GhostLife = 0.35f;
    private const float ColorReturnDuration = 0.4f;
    private float _nextGhostTime;
    private float _returnStart = -1f;
    private bool _wasDashing;

    private static Color ResolveDashColor()
    {
        CharacterSO current = CharacterManager.Instance != null ? CharacterManager.Instance.Current : null;
        ResonanceManager manager = ResonanceManager.Instance;
        if (current == null || manager == null) return Color.white;
        for (int i = 0; i < manager.iconSlots.Count; i++)
        {
            ResonanceIconSlot slot = manager.iconSlots[i];
            if (slot != null && slot.id == current.baseResonance)
            {
                Color c = slot.gaugeColor;
                c.a = 1f;
                return c;
            }
        }
        return Color.white;
    }

    private void UpdateDashEffect()
    {
        float now = Time.time;
        if (_player.isDashing)
        {
            if (!_wasDashing)
            {
                _wasDashing = true;
                _nextGhostTime = now;
                _sprite.overlayColor = ResolveDashColor();
            }
            _sprite.overlayStrength = 1f;
            if (now >= _nextGhostTime)
            {
                _sprite.SpawnGhost(now, GhostLife, _sprite.overlayColor);
                _nextGhostTime = now + GhostInterval;
            }
            return;
        }

        if (_wasDashing)
        {
            _wasDashing = false;
            _returnStart = now;
        }

        if (_returnStart < 0f)
        {
            _sprite.overlayStrength = 0f;
            return;
        }

        float t = Mathf.Clamp01((now - _returnStart) / ColorReturnDuration);
        float eased = 1f - (1f - t) * (1f - t) * (1f - t);
        _sprite.overlayStrength = 1f - eased;
        if (t >= 1f) _returnStart = -1f;
    }

    private void Awake()
    {
        _player = GetComponent<PlayerManager>();
        _sprite = GetComponent<IndirectSpriteActor>();
    }

    internal void PlayManualAttack(ushort clip, Vector3 direction, float spriteScale)
    {
        if (_sprite == null) return;
        _appliedClip = -1;
        _sprite.verticalOffset = 0f;
        _sprite.animSpeed = 1f;
        _sprite.AnimationScale = spriteScale;
        _sprite.SetFacing(direction);
        _sprite.Play(clip);
    }

    internal void EndManualAttack()
    {
        if (_sprite != null) _sprite.AnimationScale = 1f;
    }

    private void Update()
    {
        if (_player == null || _sprite == null || _player.isDead || _player.ActiveManualAttack != null)
            return;

        if (_appliedClip != walkClip)
        {
            _appliedClip = walkClip;
            _sprite.Play(walkClip);
            _still = true;
            _stillSince = -1f;
        }

        _sprite.verticalOffset = bobAmplitude > 0f ? Mathf.Sin(Time.time * bobSpeed) * bobAmplitude : 0f;

        if (_player.hasFacing) _sprite.SetFacing(_player.facingDirection);

        Vector3 v = _player.moveVelocity;
        v.y = 0f;
        bool stillNow = v.sqrMagnitude <= 0.01f;
        if (!stillNow) _stillSince = -1f;
        else if (_stillSince < 0f) _stillSince = Time.time;
        bool still = stillNow && Time.time - _stillSince >= StillDelay;
        if (!still && _still) _sprite.Play(walkClip);
        _still = still;
        _sprite.animSpeed = still ? 0f : 1f;

        UpdateDashEffect();
    }
}
