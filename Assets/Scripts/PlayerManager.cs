using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class PlayerManager : MonoBehaviour
{
    public static PlayerManager Instance { get; private set; }

    public float speed = 5f;
    public float jumpForce = 7.9f;
    public float baseAttackDamage = 100f;
    public float baseAttackRange = 5f;
    public float dashSpeed = 18f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 3f;
    public float acceleration = 90f;
    public float deceleration = 70f;
    public float airControl = 0.6f;
    public float gravityMultiplier = 1.35f;
    public float fallGravityMultiplier = 2.5f;
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;
    public float dashEndSpeedRatio = 0.35f;
    public float hp = 1000f;
    public bool isDead;

    private const float ManualAttackDuration = 0.32f;
    private const float ManualAttackCooldown = 0.4f;
    private const float ManualAttackHitTime = 0.096f;
    private const float ManualLungeDuration = 0.16f;
    private const float ManualLungeDistance = 0.6f;
    private const float ManualAttackRadius = 2.2f;
    private const float ManualAttackArc = 100f;
    private const float ManualComboWindow = 1f;

    public CharacterSO ActiveManualAttack { get; private set; }
    private float _manualAttackElapsed;
    private readonly System.Collections.Generic.HashSet<EnemyBase> _manualHitEnemies = new System.Collections.Generic.HashSet<EnemyBase>();
    private Vector3 _manualAttackDirection;
    private int _nextManualComboStep;
    private float _manualComboDeadline;
    private int _queuedManualComboStep = -1;
    private Vector3 _queuedManualAttackDirection;

    private Rigidbody _rb;
    private bool _isGrounded = true;
    private int _jumpsUsed;
    private float _nextAttackTime;
    private float _nextMeleeTime;
    private float _nextProjectileTime;
    private int _volleyIndex;
    private readonly System.Collections.Generic.List<EnemyBase> _enemyBuffer = new System.Collections.Generic.List<EnemyBase>(32);
    private Comparison<EnemyBase> _distanceComparison;
    private EnemyBase[] _targetBuffer = new EnemyBase[0];
    private float _dashEndTime;
    private float _nextDashTime;
    private Vector3 _dashDirection;
    private float _lastGroundContactTime = -1f;
    private float _jumpPressedTime = -1f;
    private float _lastGroundedTime = -1f;
    private Vector3 _moveVelocity;
    private Vector3 _lastMoveDirection = Vector3.forward;
    private readonly System.Collections.Generic.List<int> _heldOrder = new System.Collections.Generic.List<int>(4);

    public float maxHp => Stat.Instance != null ? Mathf.Max(1f, Stat.Instance.maxHp) : 1000f;
    public float maxAllowedHp => Stat.Instance != null ? maxHp * Mathf.Max(1f, Stat.Instance.GetEffectiveStat(StatType.OverHealCap)) : maxHp;
    public float overHealRatio => maxHp > 0f ? Mathf.Max(0f, (hp - maxHp) / maxHp) : 0f;
    public bool isAirborne => !_isGrounded;
    public bool isDashing => Time.time < _dashEndTime;
    public float dashCooldownRemaining => Mathf.Max(0f, _nextDashTime - Time.time);
    public float dashCooldownRatio => dashCooldown > 0f ? Mathf.Clamp01(dashCooldownRemaining / dashCooldown) : 0f;
    public bool controlLocked { get; private set; }
    public Vector3 scriptedVelocity { get; private set; }
    public Vector3 moveVelocity => controlLocked ? scriptedVelocity : isDashing ? _dashDirection * dashSpeed : _moveVelocity;
    public Vector3 dashDirection => _dashDirection;
    public bool hasFacing => controlLocked || _heldOrder.Count > 0;
    public Vector3 facingDirection { get; private set; } = Vector3.back;
    public PlayerAnimator animator { get; private set; }
    public event Action<Vector3> OnDashStarted;
    public event Action OnDashDodged;

    public event Action<float> OnOverHealRatioChanged;
    private float _lastOverHealRatio;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        animator = GetComponent<PlayerAnimator>();
        if (animator == null) animator = gameObject.AddComponent<PlayerAnimator>();
    }

    private void Start()
    {
        _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        if (Stat.Instance != null) Stat.Instance.InitializeBaseMaxHp(hp);
        hp = maxHp;
    }

    public void SetControlLocked(bool locked)
    {
        if (locked) CancelManualAttack();
        controlLocked = locked;
        scriptedVelocity = Vector3.zero;
        _moveVelocity = Vector3.zero;
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        if (_rb == null) return;
        _rb.linearVelocity = Vector3.zero;
        _rb.isKinematic = locked;
    }

    public void DriveScripted(Vector3 velocity)
    {
        scriptedVelocity = velocity;
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        if (flat.sqrMagnitude < 0.0001f) return;
        facingDirection = Mathf.Abs(flat.x) > Mathf.Abs(flat.z)
            ? (flat.x > 0f ? Vector3.right : Vector3.left)
            : (flat.z > 0f ? Vector3.forward : Vector3.back);
    }

    private void Update()
    {
        if (isDead || controlLocked)
        {
            CancelManualAttack();
            return;
        }

        if (ActiveManualAttack == null)
        {
            UpdateMovement();
            UpdateJump();
        }

        UpdateRegeneration();
        UpdateCharacterAttack();
        if (Input.GetKeyDown(KeyCode.V)) ResonanceManager.Instance?.GetResonance<VOID>()?.Active();
        if (Input.GetKeyDown(KeyCode.B)) ResonanceManager.Instance?.GetResonance<SUBCULTURE>()?.Active();
        NotifyOverHealChange();
    }

    private void UpdateCharacterAttack()
    {
        CharacterSO current = CharacterManager.Instance?.Current;
        if (current == null)
            return;
        if (!current.useManualMeleeAttack)
        {
            UpdateAutoAttack();
            return;
        }

        if (_rb == null || isDashing || Time.timeScale <= 0f)
            return;

        bool clickedWorld = Input.GetMouseButtonDown(0) &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        if (_queuedManualComboStep < 0 && (Input.GetKeyDown(KeyCode.J) || clickedWorld))
        {
            _queuedManualComboStep = Time.time <= _manualComboDeadline ? _nextManualComboStep : 0;
            Vector3 direction = ReadMoveInput();
            if (direction.sqrMagnitude <= 0.01f)
                direction = ActiveManualAttack == null && _moveVelocity.sqrMagnitude > 0.01f
                    ? _moveVelocity : facingDirection;
            _queuedManualAttackDirection = CombatAttacks.Flatten(direction);
        }

        if (ActiveManualAttack != null || _queuedManualComboStep < 0 ||
            !BeginAttack(ref _nextMeleeTime, ManualAttackCooldown))
            return;

        int step = _queuedManualComboStep;
        _queuedManualComboStep = -1;
        _nextManualComboStep = (step + 1) % current.ManualComboLength;
        _manualComboDeadline = Time.time + ManualComboWindow;

        ActiveManualAttack = current;
        _manualAttackElapsed = 0f;
        _manualHitEnemies.Clear();
        _manualAttackDirection = _queuedManualAttackDirection;
        facingDirection = _manualAttackDirection;
        SetManualAttackVelocity(Vector3.zero);
        animator?.PlayManualAttack(current.GetManualAttackClip(step), _manualAttackDirection,
            current.manualAttackSpriteScale);
    }

    private void AdvanceManualAttack()
    {
        float previous = _manualAttackElapsed;
        if (previous >= ManualAttackDuration)
        {
            FinishManualAttack();
            return;
        }

        float step = Time.fixedDeltaTime;
        _manualAttackElapsed += step;
        float lungeTime = Mathf.Clamp(ManualLungeDuration - previous, 0f, step);
        float lungeSpeed = ManualLungeDistance / ManualLungeDuration * (lungeTime / step);
        SetManualAttackVelocity(_manualAttackDirection * lungeSpeed);

        if (_manualAttackElapsed >= ManualAttackHitTime)
        {
            float radius = ManualAttackRadius * AttackRangeMultiplier();
            CombatAttacks.FindEnemiesInArc(_rb.position, _manualAttackDirection, radius, ManualAttackArc, _enemyBuffer);
            for (int i = 0; i < _enemyBuffer.Count; i++)
            {
                if (_manualHitEnemies.Add(_enemyBuffer[i]))
                    HitEnemy(_enemyBuffer[i], 1f, 1f);
            }
        }
    }

    internal void CancelManualAttack()
    {
        _queuedManualComboStep = -1;
        _nextManualComboStep = 0;
        _manualComboDeadline = 0f;
        FinishManualAttack();
    }

    private void FinishManualAttack()
    {
        if (ActiveManualAttack == null)
            return;
        ActiveManualAttack = null;
        animator?.EndManualAttack();
        if (_rb != null && !_rb.isKinematic)
            SetManualAttackVelocity(Vector3.zero);
    }

    private void SetManualAttackVelocity(Vector3 horizontal)
    {
        _moveVelocity = horizontal;
        _rb.linearVelocity = new Vector3(horizontal.x, _rb.linearVelocity.y, horizontal.z);
    }

    private void UpdateAutoAttack()
    {
        CharacterManager characters = CharacterManager.Instance;
        if (characters == null || characters.Current == null) return;

        System.Collections.Generic.List<EnemyBase> active = EnemyBase.ActiveEnemies;
        if (_targetBuffer.Length < active.Count) _targetBuffer = new EnemyBase[Mathf.NextPowerOfTwo(active.Count)];
        int count = 0;
        for (int i = 0; i < active.Count; i++)
        {
            EnemyBase enemy = active[i];
            if (enemy != null && !enemy.isDead) _targetBuffer[count++] = enemy;
        }
        for (int i = count; i < _targetBuffer.Length && _targetBuffer[i] != null; i++) _targetBuffer[i] = null;

        characters.TryAttack(_targetBuffer);
    }

    private static Vector3 ReadMoveInput() =>
        Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")), 1f);

    private void UpdateMovement()
    {
        if (_rb == null) return;

        float moveMult = Stat.Instance != null ? Mathf.Max(0.1f, Stat.Instance.GetEffectiveStat(StatType.MovementSpeed)) : 1f;
        Vector3 input = ReadMoveInput();
        if (input.sqrMagnitude > 0.01f) _lastMoveDirection = input.normalized;
        UpdateFacing(input);

        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.LeftControl)) TryDash(input);

        if (isDashing)
        {
            _moveVelocity = _dashDirection * dashSpeed * dashEndSpeedRatio;
            _rb.linearVelocity = new Vector3(_dashDirection.x * dashSpeed, _rb.linearVelocity.y, _dashDirection.z * dashSpeed);
            return;
        }

        Vector3 target = input * speed * moveMult;
        float rate = (input.sqrMagnitude > 0.01f ? acceleration : deceleration) * (_isGrounded ? 1f : airControl);
        _moveVelocity = Vector3.MoveTowards(_moveVelocity, target, rate * Time.deltaTime);
        _rb.linearVelocity = new Vector3(_moveVelocity.x, _rb.linearVelocity.y, _moveVelocity.z);
    }

    private void UpdateFacing(Vector3 input)
    {
        SyncHeld(0, input.x > 0.01f);
        SyncHeld(1, input.x < -0.01f);
        SyncHeld(2, input.z > 0.01f);
        SyncHeld(3, input.z < -0.01f);

        if (_heldOrder.Count == 0) return;
        Vector3 dir;
        switch (_heldOrder[_heldOrder.Count - 1])
        {
            case 0: dir = Vector3.right; break;
            case 1: dir = Vector3.left; break;
            case 2: dir = Vector3.forward; break;
            default: dir = Vector3.back; break;
        }
        facingDirection = dir;
    }

    private void SyncHeld(int id, bool held)
    {
        int index = _heldOrder.IndexOf(id);
        if (held && index < 0) _heldOrder.Add(id);
        else if (!held && index >= 0) _heldOrder.RemoveAt(index);
    }

    public bool TryDash(Vector3 direction)
    {
        if (isDead || _rb == null || ActiveManualAttack != null || Time.time < _nextDashTime) return false;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f) direction = _lastMoveDirection;
        _dashDirection = direction.normalized;
        _dashEndTime = Time.time + dashDuration;
        _nextDashTime = Time.time + Mathf.Max(dashDuration, dashCooldown);
        CombatEventBus.PublishDash();
        OnDashStarted?.Invoke(_dashDirection);
        return true;
    }

    private void OnCollisionStay(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.6f)
            {
                _lastGroundContactTime = Time.time;
                return;
            }
        }
    }

    private void UpdateJump()
    {
        if (_rb == null) return;

        bool groundedNow = Time.time - _lastGroundContactTime < 0.08f && _rb.linearVelocity.y < 0.5f;
        if (groundedNow != _isGrounded)
        {
            _isGrounded = groundedNow;
            if (_isGrounded)
            {
                _jumpsUsed = 0;
                CombatEventBus.PublishStateExited(PlayerStateType.Airborne);
            }
            else
            {
                CombatEventBus.PublishStateEntered(PlayerStateType.Airborne);
            }
        }

        if (_isGrounded) _lastGroundedTime = Time.time;
        if (Input.GetKeyDown(KeyCode.Space)) _jumpPressedTime = Time.time;

        int maxJumps = 1 + (Stat.Instance != null ? Mathf.Max(0, Mathf.FloorToInt(Stat.Instance.additionalJumps)) : 0);
        bool buffered = Time.time - _jumpPressedTime <= jumpBufferTime;
        bool coyote = _jumpsUsed == 0 && Time.time - _lastGroundedTime <= coyoteTime;
        if (buffered && (_jumpsUsed < maxJumps || coyote))
        {
            _jumpPressedTime = -1f;
            _jumpsUsed++;
            if (_isGrounded)
            {
                _isGrounded = false;
                CombatEventBus.PublishStateEntered(PlayerStateType.Airborne);
            }
            _lastGroundContactTime = -1f;
            _lastGroundedTime = -1f;
            _rb.linearVelocity = new Vector3(_rb.linearVelocity.x, jumpForce, _rb.linearVelocity.z);
        }
    }

    private void FixedUpdate()
    {
        if (_rb == null || isDead || controlLocked) return;
        if (ActiveManualAttack != null) AdvanceManualAttack();
        if (!_rb.useGravity) return;
        float multiplier = _rb.linearVelocity.y < 0f && !isDashing ? fallGravityMultiplier : gravityMultiplier;
        float extra = multiplier - 1f;
        if (extra > 0f) _rb.AddForce(Physics.gravity * extra, ForceMode.Acceleration);
    }

    private void UpdateRegeneration()
    {
        Stat stat = Stat.Instance;
        if (stat == null || stat.healthRegeneration <= 0f) return;

        if (hp < maxHp)
        {
            float regenAmount = maxHp * stat.healthRegeneration * Time.deltaTime;
            Heal(regenAmount);
        }
    }

    private void NotifyOverHealChange()
    {
        float current = overHealRatio;
        if (!Mathf.Approximately(current, _lastOverHealRatio))
        {
            _lastOverHealRatio = current;
            OnOverHealRatioChanged?.Invoke(current);
        }
    }

    public float Heal(float amount, bool allowOverheal = false, bool fromPill = false)
    {
        if (isDead || amount <= 0f) return 0f;
        SUBCULTURE subculture = ResonanceManager.Instance?.GetResonance<SUBCULTURE>();
        if (!fromPill && subculture != null && subculture.isOverdoseActive) return 0f;

        Stat stat = Stat.Instance;
        float mult = stat != null ? Mathf.Max(0f, stat.healingMultiplier) : 1f;
        float cap = allowOverheal ? maxAllowedHp : maxHp;
        if (hp >= cap) return 0f;
        float before = hp;
        hp = Mathf.Min(cap, hp + amount * mult);
        NotifyOverHealChange();
        return hp - before;
    }

    public bool TrySacrificeHealth(float amount)
    {
        if (isDead || amount <= 0f || hp <= amount) return false;
        hp -= amount;
        NotifyOverHealChange();
        CombatEventBus.PublishHealthSacrificed(amount);
        return true;
    }

    private void OnEnemyAttackDodged()
    {
        CombatEventBus.PublishDodge();
        if (ResonanceManager.Instance != null)
        {
            FAIRYTALE fairytale = ResonanceManager.Instance.GetResonance<FAIRYTALE>();
            if (fairytale != null) fairytale.OnDodge();
        }
    }

    public void TakeDamage(float rawDamage) => TakeDamage(rawDamage, false);

    public void TakeDamage(float rawDamage, bool isCritical)
    {
        if (isDead || rawDamage <= 0f) return;

        Stat stat = Stat.Instance;
        if (isDashing)
        {
            OnEnemyAttackDodged();
            OnDashDodged?.Invoke();
            return;
        }

        if (stat != null && UnityEngine.Random.value < Mathf.Clamp(stat.dodgeRate, 0f, 0.99f))
        {
            OnEnemyAttackDodged();
            return;
        }

        float def = stat != null ? Mathf.Max(0.01f, stat.GetEffectiveStat(StatType.Def)) : 1f;
        float takenMult = stat != null ? Mathf.Max(0f, stat.damageTakenMultiplier) : 1f;
        float finalDamage = (rawDamage / def) * takenMult;
        if (isCritical && stat != null) finalDamage *= 1f + stat.criticalDamageTaken;

        hp -= finalDamage;
        NotifyOverHealChange();

        if (hp > 0f) return;

        DeathContext deathCtx = new DeathContext();
        CombatEventBus.PublishBeforeDeath(deathCtx);
        if (deathCtx.isPrevented)
        {
            hp = Mathf.Clamp(maxHp * deathCtx.healRatio, 1f, maxAllowedHp);
            NotifyOverHealChange();
            return;
        }

        hp = 0f;
        isDead = true;
    }

    private bool BeginAttack(ref float nextTime, float cooldown)
    {
        if (isDead || Time.time < nextTime) return false;

        ResonanceManager manager = ResonanceManager.Instance;
        if (manager != null)
        {
            foreach (Resonance resonance in manager.resonances)
                if (resonance != null) resonance.OnAttack();
        }

        Stat stat = Stat.Instance;
        float atkSpeed = stat != null ? Mathf.Clamp(stat.GetEffectiveStat(StatType.AttackSpeed), 0.1f, 9.99f) : 1f;
        nextTime = Time.time + cooldown / atkSpeed;
        return true;
    }

    private static float AttackRangeMultiplier()
    {
        Stat stat = Stat.Instance;
        return stat != null ? Mathf.Max(0f, stat.attackRange) : 1f;
    }

    private static int ExtraProjectileCount()
    {
        Stat stat = Stat.Instance;
        CYBER cyber = ResonanceManager.Instance?.GetResonance<CYBER>();
        return (stat != null ? Mathf.Max(0, Mathf.FloorToInt(stat.additionalProjectiles)) : 0) + (cyber != null ? cyber.ProjectileCount : 0);
    }

    private static float ExtraProjectileDamageMultiplier()
    {
        Stat stat = Stat.Instance;
        CYBER cyber = ResonanceManager.Instance?.GetResonance<CYBER>();
        float mult = stat != null ? Mathf.Max(0f, stat.GetEffectiveStat(StatType.AdditionalProjectileDamageMultiplier)) : 1f;
        if (cyber != null && cyber.ProjectileCount > 0) mult = Mathf.Max(0f, mult + cyber.ProjectileDamageMultiplier - 1f);
        return mult;
    }

    public float RollDamage(float skillMultiplier, float damageScale)
    {
        Stat stat = Stat.Instance;
        float atk = stat != null ? Mathf.Max(0.01f, stat.GetEffectiveStat(StatType.Atk)) : 1f;
        float critRate = stat != null ? Mathf.Clamp01(stat.GetEffectiveStat(StatType.CriticalRate)) : 0f;
        float critDmg = stat != null ? Mathf.Max(1f, stat.GetEffectiveStat(StatType.CriticalDamage)) : 2f;
        float dealtMult = stat != null ? Mathf.Max(0f, stat.damageDealtMultiplier) : 1f;
        float extraDmg = stat != null ? stat.additionalDamage : 0f;

        float dmg = (baseAttackDamage * skillMultiplier * atk + extraDmg) * damageScale * dealtMult;
        return UnityEngine.Random.value < critRate ? dmg * critDmg : dmg;
    }

    public void HitEnemy(EnemyBase enemy, float skillMultiplier, float damageScale)
    {
        if (enemy == null || enemy.isDead) return;

        Stat stat = Stat.Instance;
        ResonanceManager manager = ResonanceManager.Instance;
        float atk = stat != null ? Mathf.Max(0.01f, stat.GetEffectiveStat(StatType.Atk)) : 1f;
        float critRate = stat != null ? Mathf.Clamp01(stat.GetEffectiveStat(StatType.CriticalRate)) : 0f;
        float critDmg = stat != null ? Mathf.Max(1f, stat.GetEffectiveStat(StatType.CriticalDamage)) : 2f;
        float dealtMult = stat != null ? Mathf.Max(0f, stat.damageDealtMultiplier) : 1f;
        float extraDmg = stat != null ? stat.additionalDamage : 0f;

        bool isCrit = UnityEngine.Random.value < critRate;
        float dmg = (baseAttackDamage * skillMultiplier * atk + extraDmg) * damageScale;
        if (isCrit) dmg *= critDmg;

        DamageContext ctx = new DamageContext
        {
            target = enemy,
            baseDamage = dmg,
            multiplier = dealtMult,
            isCritical = isCrit,
            source = DamageSource.BasicAttack
        };

        if (stat != null)
        {
            if (enemy.isBurning && enemy.isBleeding)
            {
                ctx.multiplier *= stat.burnAndBleedDamageMultiplier;
            }
            if (enemy.isBurning)
            {
                ctx.bonusLifeSteal += stat.burnTargetLifeSteal;
            }
        }

        CombatEventBus.PublishBasicAttackHit(enemy, ctx);
        CombatEventBus.PublishAnyHit(enemy, ctx);
        float dealt = enemy.TakeDamage(ctx);
        if (stat != null && dealt > 0f && stat.baseBleedFraction > 0f)
            enemy.ApplyBleed(dealt * stat.baseBleedFraction, 1f);
        int stacks = VOID.CurrentStacks;
        if (!enemy.isDead && stacks > 0)
        {
            enemy.TakeDamage(new DamageContext
            {
                baseDamage = stacks * (30f + (stat != null ? stat.voidBonusDamagePerStack : 0f)),
                source = DamageSource.Void
            });
        }
        manager?.OnAttackHit(new[] { enemy }, isCrit);
    }

    public bool TryBasicAttack(EnemyBase[] targets, float baseSkillMultiplier = 1f)
    {
        if (isDead || targets == null || targets.Length == 0) return false;
        if (Time.time < _nextAttackTime) return false;

        float attackRange = baseAttackRange * AttackRangeMultiplier();
        bool anyInRange = false;
        for (int i = 0; i < targets.Length && !anyInRange; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;
            Vector3 offset = enemy.transform.position - transform.position;
            offset.y = 0f;
            anyInRange = offset.sqrMagnitude <= attackRange * attackRange;
        }
        if (!anyInRange || !BeginAttack(ref _nextAttackTime, 1f)) return false;

        int extraProjectiles = ExtraProjectileCount();
        float extraProjMult = ExtraProjectileDamageMultiplier();

        for (int i = 0; i < targets.Length; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;
            Vector3 offset = enemy.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > attackRange * attackRange) continue;

            for (int projectile = 0; projectile <= extraProjectiles && !enemy.isDead; projectile++)
                HitEnemy(enemy, baseSkillMultiplier, projectile == 0 ? 1f : extraProjMult);
        }

        return true;
    }

    public bool TryMeleeAttack(MeleeAttackData data)
    {
        if (isDead || data == null || Time.time < _nextMeleeTime) return false;

        float radius = data.radius * AttackRangeMultiplier();
        EnemyBase nearest = CombatAttacks.FindNearestEnemy(transform.position, radius, _enemyBuffer);
        if (nearest == null) return false;
        if (!BeginAttack(ref _nextMeleeTime, data.cooldown)) return false;

        Vector3 forward = CombatAttacks.Flatten(nearest.transform.position - transform.position);
        CombatAttacks.FindEnemiesInArc(transform.position, forward, radius, data.arcAngle, _enemyBuffer);
        _distanceComparison ??= CompareByDistance;
        _enemyBuffer.Sort(_distanceComparison);

        int hits = Mathf.Min(_enemyBuffer.Count, Mathf.Max(1, data.maxTargets));
        for (int i = 0; i < hits; i++)
            HitEnemy(_enemyBuffer[i], data.damageMultiplier, 1f);

        return true;
    }

    public bool TryProjectileAttack(ProjectileAttackData data)
    {
        if (isDead || data == null || Time.time < _nextProjectileTime) return false;

        EnemyBase nearest = CombatAttacks.FindNearestEnemy(transform.position, data.range * AttackRangeMultiplier(), _enemyBuffer);
        if (nearest == null) return false;
        if (!BeginAttack(ref _nextProjectileTime, data.cooldown)) return false;

        float skillMultiplier = data.damageMultiplier;
        float extraMult = ExtraProjectileDamageMultiplier();
        int baseCount = Mathf.Max(1, data.count);

        CombatAttacks.FireProjectiles(data, ExtraProjectileCount(), transform.position,
            nearest.transform.position - transform.position, _volleyIndex++, CombatTeam.Player,
            (enemy, shot) => HitEnemy(enemy, skillMultiplier, shot < baseCount ? 1f : extraMult), null);

        return true;
    }

    private int CompareByDistance(EnemyBase a, EnemyBase b)
    {
        Vector3 origin = transform.position;
        float da = (a.transform.position - origin).sqrMagnitude;
        float db = (b.transform.position - origin).sqrMagnitude;
        return da.CompareTo(db);
    }
}
