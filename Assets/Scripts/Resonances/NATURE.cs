using System.Collections.Generic;
using UnityEngine;

public class NATURE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.NATURE;

    private static readonly float[] InitialAreaRadius =
        { 0f, 0f, 0f, 1.5f, 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 5f, 11f };

    private static readonly float[] AreaRadiusIncreasePerAttack =
        { 0f, 0f, 0f, 0.05f, 0.075f, 0.1f, 0.125f, 0.15f, 0.2f, 0.25f, 0.3f, 1.1f };

    private static readonly float[] MaxAreaRadius =
        { 0f, 0f, 0f, 4f, 5f, 6f, 7f, 8f, 10f, 12f, 15f, float.PositiveInfinity };

    private static readonly float[] AreaCreationCooldownSeconds =
        { 0f, 0f, 0f, 30f, 27f, 24f, 21f, 18f, 15f, 12f, 9f, 0f };

    private static readonly float[] PlayerAttackPowerIncrease =
        { 0f, 0f, 0f, 0.05f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f, 1.1f };

    private static readonly float[] PlayerDamageTakenReduction =
        { 0f, 0f, 0f, 0.05f, 0.075f, 0.1f, 0.125f, 0.15f, 0.2f, 0.25f, 0.3f, 0.55f };

    private static readonly float[] PlayerHealFractionPerSecond =
        { 0f, 0f, 0f, 0.005f, 0.0075f, 0.01f, 0.0125f, 0.015f, 0.02f, 0.025f, 0.03f, 0.11f };

    private static readonly float[] EnemyMoveSpeedReduction =
        { 0f, 0f, 0f, 0.05f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f, 0.7f };

    private static readonly float[] EnemyDamageDealtReduction =
        { 0f, 0f, 0f, 0.05f, 0.075f, 0.1f, 0.125f, 0.15f, 0.2f, 0.25f, 0.3f, 0.55f };

    private static readonly int[] EnemyDamagePerSecond =
        { 0, 0, 0, 0, 0, 0, 0, 0, 200, 300, 400, 1100 };

    private bool playerInNatureArea;
    private int playerBuffLv;
    private float nextAreaTime;

    public override void Passive()
    {
        base.Passive();
    }

    public override void Active()
    {
        base.Active();
    }

    public override void OnAttack()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || resonanceLv < 3) return;
        int level = Mathf.Min(resonanceLv, 11);
        Vector3 position = player.transform.position;
        NatureZone zone = CombatHelper.GetContainingNatureZone(position);
        if (zone != null)
        {
            zone.Expand(AreaRadiusIncreasePerAttack[level]);
        }
        else if (Time.time >= nextAreaTime)
        {
            CreateNatureArea(position, float.PositiveInfinity);
            nextAreaTime = Time.time + AreaCreationCooldownSeconds[level];
        }
    }

    public override void OnAttackHit()
    {
        base.OnAttackHit();
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
        if (playerInNatureArea) EnterNatureArea();
        else ExitNatureArea();
    }

    public float GetMaxAreaRadius()
    {
        int level = Mathf.Clamp(resonanceLv, 0, MaxAreaRadius.Length - 1);
        return MaxAreaRadius[level] > 0f
            ? MaxAreaRadius[level] + (Stat.Instance != null ? Stat.Instance.natureZoneMaxRadius : 0f)
            : float.PositiveInfinity;
    }

    public NatureZone CreateNatureArea(Vector3 position, float duration = 15f)
    {
        int level = Mathf.Clamp(resonanceLv, 0, InitialAreaRadius.Length - 1);
        float baseRadius = InitialAreaRadius[level] > 0f ? InitialAreaRadius[level] : 1.5f;
        float radius = baseRadius + (Stat.Instance != null ? Stat.Instance.natureZoneRadius : 0f);
        float dps = EnemyDamagePerSecond[level];

        GameObject go = new GameObject("NatureZone");
        go.transform.position = position;
        NatureZone zone = go.AddComponent<NatureZone>();
        zone.Initialize(this, radius, dps, duration);
        return zone;
    }

    public void EnterNatureArea()
    {
        bool wasInArea = playerInNatureArea;
        playerInNatureArea = true;
        int level = Mathf.Clamp(resonanceLv, 0, PlayerAttackPowerIncrease.Length - 1);
        ApplyPlayerAreaStats(level);
        if (!wasInArea) CombatEventBus.PublishStateEntered(PlayerStateType.NatureZone);
    }

    public void ExitNatureArea()
    {
        bool wasInArea = playerInNatureArea;
        playerInNatureArea = false;
        ApplyPlayerAreaStats(0);
        if (wasInArea) CombatEventBus.PublishStateExited(PlayerStateType.NatureZone);
    }

    public void EnterNatureArea(EnemyBase enemy)
    {
        if (enemy == null) return;

        int level = Mathf.Clamp(resonanceLv, 0, EnemyMoveSpeedReduction.Length - 1);
        enemy.natureMoveSpeedReduction = EnemyMoveSpeedReduction[level];
        enemy.natureDamageDealtReduction = EnemyDamageDealtReduction[level];
    }

    public void ExitNatureArea(EnemyBase enemy)
    {
        if (enemy == null) return;

        enemy.natureMoveSpeedReduction = 0f;
        enemy.natureDamageDealtReduction = 0f;
    }

    private void ApplyPlayerAreaStats(int level)
    {
        Stat stat = Stat.Instance;
        if (stat == null || playerBuffLv == level) return;

        stat.DoEffect(StatType.Atk, PlayerAttackPowerIncrease[level] - PlayerAttackPowerIncrease[playerBuffLv], 0f);
        stat.DoEffect(StatType.DamageTakenMultiplier, PlayerDamageTakenReduction[playerBuffLv] - PlayerDamageTakenReduction[level], 0f);
        stat.DoEffect(StatType.HealthRegeneration, PlayerHealFractionPerSecond[level] - PlayerHealFractionPerSecond[playerBuffLv], 0f);
        playerBuffLv = level;
    }
}
