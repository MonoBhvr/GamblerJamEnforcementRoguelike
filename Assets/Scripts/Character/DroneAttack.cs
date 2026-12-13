using System.Collections.Generic;
using UnityEngine;

public abstract class DroneAttack : MonoBehaviour
{
    protected static readonly Quaternion FlatRotation = Quaternion.Euler(90f, 0f, 0f);

    [SerializeField] private float side = -1f;
    [SerializeField] private float sideOffset = 0.7f;
    [SerializeField] private float heightOffset = 0.5f;
    [SerializeField] private float backOffset = 0f;
    [SerializeField] private float followSmoothTime = 0.12f;
    [SerializeField] private float bobAmplitude = 0.1f;
    [SerializeField] private float bobSpeed = 2.5f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float attackRange = 9f;
    [SerializeField] private float fireInterval = 0.35f;
    [SerializeField] private float aimTolerance = 8f;
    [SerializeField] private bool attackWhileHeld = true;
    [SerializeField] private float recoilDistance = 0.35f;
    [SerializeField] private float recoilRecovery = 14f;

    private readonly List<EnemyBase> _buffer = new List<EnemyBase>();
    private SpriteRenderer[] _renderers;
    private Vector3 _velocity;
    private Vector3 _basePosition;
    private Vector3 _recoil;
    private float _yaw;
    private float _nextFireTime;
    private bool _active = true;
    private bool _initialized;

    protected abstract void Attack(PlayerManager player, Vector3 direction);

    protected float Side => side;
    protected float Yaw => _yaw;

    protected virtual void OnDroneActivated() { }
    protected virtual void OnDroneDeactivated() { }

    protected virtual void Awake()
    {
        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
    }

    private void LateUpdate()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null) return;

        if (!_initialized)
        {
            _basePosition = FollowPosition(player);
            transform.position = _basePosition;
            _initialized = true;
        }

        bool shouldBeActive = !player.isDead;
        if (shouldBeActive != _active)
        {
            _active = shouldBeActive;
            for (int i = 0; i < _renderers.Length; i++) _renderers[i].enabled = _active;
            if (_active)
            {
                _basePosition = FollowPosition(player);
                _recoil = Vector3.zero;
                OnDroneActivated();
            }
            else
            {
                OnDroneDeactivated();
            }
        }

        if (!_active) return;

        _basePosition = Vector3.SmoothDamp(_basePosition, FollowPosition(player), ref _velocity, followSmoothTime);
        _recoil *= Mathf.Exp(-recoilRecovery * Time.deltaTime);
        transform.position = _basePosition + _recoil;

        bool hasTarget = TryFindTarget(out Vector3 targetPosition);
        float targetYaw = _yaw;
        Vector3 direction = Vector3.forward;
        if (hasTarget)
        {
            Vector3 toTarget = targetPosition - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                direction = toTarget.normalized;
                targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, turnSpeed * Time.deltaTime);
            }
        }

        transform.rotation = Quaternion.Euler(0f, _yaw, 0f) * FlatRotation;

        if (!hasTarget || Time.time < _nextFireTime) return;
        if (attackWhileHeld && !Input.GetMouseButton(0)) return;
        if (Mathf.Abs(Mathf.DeltaAngle(_yaw, targetYaw)) > aimTolerance) return;

        _nextFireTime = Time.time + fireInterval / AttackSpeedScale();
        _recoil -= direction * recoilDistance;
        Attack(player, direction);
    }

    private bool TryFindTarget(out Vector3 position)
    {
        float range = attackRange * AttackRangeScale();
        EnemyBase enemy = CombatAttacks.FindNearestEnemy(transform.position, range, _buffer);
        if (enemy != null)
        {
            position = enemy.transform.position;
            return true;
        }

        GameSimulationController simulation = GameSimulationController.Active;
        if (simulation != null) return simulation.TryFindNearestEnemy(transform.position, range, out position);

        position = default;
        return false;
    }

    private Vector3 FollowPosition(PlayerManager player)
    {
        Vector3 p = player.transform.position;
        float bob = Mathf.Sin(Time.time * bobSpeed + side) * bobAmplitude;
        return new Vector3(p.x + side * sideOffset, p.y + heightOffset + bob, p.z - backOffset);
    }

    private static float AttackRangeScale()
    {
        Stat stat = Stat.Instance;
        return stat != null ? Mathf.Max(0f, stat.attackRange) : 1f;
    }

    private static float AttackSpeedScale()
    {
        Stat stat = Stat.Instance;
        return stat != null ? Mathf.Clamp(stat.GetEffectiveStat(StatType.AttackSpeed), 0.1f, 9.99f) : 1f;
    }
}
