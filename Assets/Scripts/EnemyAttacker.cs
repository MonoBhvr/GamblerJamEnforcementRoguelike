using System;
using UnityEngine;

[RequireComponent(typeof(EnemyBase))]
public class EnemyAttacker : MonoBehaviour
{
    public EnemyAttackProfile profile;

    private EnemyBase _enemy;
    private float _nextMeleeTime;
    private float _nextProjectileTime;
    private float _meleeResolveTime = -1f;
    private Vector3 _meleeForward;
    private int _volleyIndex;
    private Action<PlayerManager> _onProjectileHitPlayer;

    private void Awake()
    {
        _enemy = GetComponent<EnemyBase>();
        _onProjectileHitPlayer = HitPlayerWithProjectile;
    }

    private void OnEnable()
    {
        _meleeResolveTime = -1f;
    }

    private void Update()
    {
        PlayerManager player = PlayerManager.Instance;
        if (profile == null || _enemy.isDead || player == null || player.isDead) return;

        if (!_enemy.canAttack)
        {
            _meleeResolveTime = -1f;
            return;
        }

        if (_meleeResolveTime >= 0f)
        {
            if (Time.time >= _meleeResolveTime) ResolveMelee(player);
            return;
        }

        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (profile.useMelee && Time.time >= _nextMeleeTime && distance <= profile.melee.radius + CombatAttacks.PlayerHitRadius)
        {
            BeginMelee(player, toPlayer);
            return;
        }

        if (profile.useProjectile && Time.time >= _nextProjectileTime && distance <= profile.projectile.range)
            FireProjectiles(toPlayer);
    }

    private void BeginMelee(PlayerManager player, Vector3 toPlayer)
    {
        MeleeAttackData data = profile.melee;
        _nextMeleeTime = Time.time + data.cooldown;
        _meleeForward = CombatAttacks.Flatten(toPlayer);

        if (data.windup <= 0f)
        {
            _meleeResolveTime = Time.time;
            ResolveMelee(player);
            return;
        }

        _meleeResolveTime = Time.time + data.windup;
    }

    private void ResolveMelee(PlayerManager player)
    {
        _meleeResolveTime = -1f;
        if (!CombatAttacks.IsPlayerInMelee(transform.position, _meleeForward, profile.melee, player)) return;
        player.TakeDamage(profile.damage * profile.melee.damageMultiplier * _enemy.damageDealtMultiplier);
    }

    private void FireProjectiles(Vector3 toPlayer)
    {
        ProjectileAttackData data = profile.projectile;
        _nextProjectileTime = Time.time + data.cooldown;
        CombatAttacks.FireProjectiles(data, 0, transform.position, toPlayer, _volleyIndex++, CombatTeam.Enemy,
            null, _onProjectileHitPlayer);
    }

    private void HitPlayerWithProjectile(PlayerManager player)
    {
        if (profile == null || _enemy == null) return;
        player.TakeDamage(profile.damage * profile.projectile.damageMultiplier * _enemy.damageDealtMultiplier);
    }
}
