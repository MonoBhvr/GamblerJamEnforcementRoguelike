using System;
using UnityEngine;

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

    public ushort walkClip = 0;

    private Rigidbody _rb;
    private IndirectSpriteActor _spriteActor;
    private bool _spriteStill = true;
    private bool _isGrounded = true;
    private int _jumpsUsed;
    private float _nextAttackTime;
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
    public Vector3 moveVelocity => isDashing ? _dashDirection * dashSpeed : _moveVelocity;
    public Vector3 dashDirection => _dashDirection;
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
    }

    private void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _spriteActor = GetComponent<IndirectSpriteActor>();
        if (Stat.Instance != null) Stat.Instance.InitializeBaseMaxHp(hp);
        hp = maxHp;
    }

    private void Update()
    {
        if (isDead) return;

        UpdateMovement();
        UpdateJump();
        UpdateSpriteClip();
        UpdateRegeneration();
        if (Input.GetKeyDown(KeyCode.V)) ResonanceManager.Instance?.GetResonance<VOID>()?.Active();
        if (Input.GetKeyDown(KeyCode.B)) ResonanceManager.Instance?.GetResonance<SUBCULTURE>()?.Active();
        NotifyOverHealChange();
    }

    private void UpdateSpriteClip()
    {
        if (_spriteActor == null) return;
        Vector3 v = moveVelocity;
        v.y = 0f;
        bool still = isDashing || isAirborne || v.sqrMagnitude <= 0.01f;
        if (!still && _spriteStill) _spriteActor.Play(walkClip);
        _spriteStill = still;
        _spriteActor.animSpeed = still ? 0f : 1f;
    }

    private void UpdateMovement()
    {
        if (_rb == null) return;

        float moveMult = Stat.Instance != null ? Mathf.Max(0.1f, Stat.Instance.GetEffectiveStat(StatType.MovementSpeed)) : 1f;
        Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 1f) input.Normalize();
        if (input.sqrMagnitude > 0.01f) _lastMoveDirection = input.normalized;
        UpdateFacing();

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

    private void UpdateFacing()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        SyncHeld(0, h > 0.01f);
        SyncHeld(1, h < -0.01f);
        SyncHeld(2, v > 0.01f);
        SyncHeld(3, v < -0.01f);

        if (_heldOrder.Count == 0 || _spriteActor == null) return;
        Vector3 dir;
        switch (_heldOrder[0])
        {
            case 0: dir = Vector3.right; break;
            case 1: dir = Vector3.left; break;
            case 2: dir = Vector3.forward; break;
            default: dir = Vector3.back; break;
        }
        _spriteActor.SetFacing(dir);
    }

    private void SyncHeld(int id, bool held)
    {
        int index = _heldOrder.IndexOf(id);
        if (held && index < 0) _heldOrder.Add(id);
        else if (!held && index >= 0) _heldOrder.RemoveAt(index);
    }

    public bool TryDash(Vector3 direction)
    {
        if (isDead || _rb == null || Time.time < _nextDashTime) return false;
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
        if (_rb == null || isDead || !_rb.useGravity) return;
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

    public bool TryBasicAttack(EnemyBase[] targets, float baseSkillMultiplier = 1f)
    {
        if (isDead || targets == null || targets.Length == 0) return false;
        if (Time.time < _nextAttackTime) return false;

        Stat stat = Stat.Instance;
        ResonanceManager manager = ResonanceManager.Instance;
        if (manager != null)
        {
            foreach (Resonance resonance in manager.resonances)
                if (resonance != null) resonance.OnAttack();
        }
        float atkSpeed = stat != null ? Mathf.Clamp(stat.GetEffectiveStat(StatType.AttackSpeed), 0.1f, 9.99f) : 1f;
        _nextAttackTime = Time.time + (1f / atkSpeed);

        float atk = stat != null ? Mathf.Max(0.01f, stat.GetEffectiveStat(StatType.Atk)) : 1f;
        float critRate = stat != null ? Mathf.Clamp01(stat.GetEffectiveStat(StatType.CriticalRate)) : 0f;
        float critDmg = stat != null ? Mathf.Max(1f, stat.GetEffectiveStat(StatType.CriticalDamage)) : 2f;
        float dealtMult = stat != null ? Mathf.Max(0f, stat.damageDealtMultiplier) : 1f;
        float extraDmg = stat != null ? stat.additionalDamage : 0f;
        float attackRange = baseAttackRange * (stat != null ? Mathf.Max(0f, stat.attackRange) : 1f);
        CYBER cyber = manager?.GetResonance<CYBER>();
        int extraProjectiles = (stat != null ? Mathf.Max(0, Mathf.FloorToInt(stat.additionalProjectiles)) : 0) + (cyber != null ? cyber.ProjectileCount : 0);
        float extraProjMult = stat != null ? Mathf.Max(0f, stat.GetEffectiveStat(StatType.AdditionalProjectileDamageMultiplier)) : 1f;
        if (cyber != null && cyber.ProjectileCount > 0) extraProjMult = Mathf.Max(0f, extraProjMult + cyber.ProjectileDamageMultiplier - 1f);

        for (int i = 0; i < targets.Length; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;
            Vector3 offset = enemy.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > attackRange * attackRange) continue;

            EnemyBase[] hit = { enemy };
            for (int projectile = 0; projectile <= extraProjectiles && !enemy.isDead; projectile++)
            {
            bool isCrit = UnityEngine.Random.value < critRate;
            float dmg = (baseAttackDamage * baseSkillMultiplier * atk + extraDmg) * (projectile == 0 ? 1f : extraProjMult);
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
            manager?.OnAttackHit(hit, isCrit);
            }
        }

        return true;
    }
}
