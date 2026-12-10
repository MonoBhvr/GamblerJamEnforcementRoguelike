using System.Collections.Generic;
using UnityEngine;

public class FAIRYTALE : Resonance
{
    protected override resonance_id DefaultId => resonance_id.FAIRYTALE;

    private static readonly int[] StarTrailDamagePerSecond =
        { 0, 0, 0, 0, 0, 0, 100, 150, 200, 250, 300, 1100 };

    private static readonly float[] StarTrailDurationSeconds =
        { 0f, 0f, 0f, 0f, 0f, 0f, 3f, 4f, 5f, 6f, 7f, 11f };

    private static readonly float[] StarTrailWidth =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 3.3f };

    private static readonly float[] BlessingMoveSpeedIncreasePerStack =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.05f, 0.05f, 0.05f, 0.05f };

    private static readonly float[] BlessingAttackSpeedIncreasePerStack =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.025f, 0.025f, 0.025f, 0.025f };

    private static readonly float[] BlessingDurationSeconds =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 5f, 7f, 9f, 11f };

    private static readonly int[] BlessingStacksPerDodge =
        { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 3 };

    private static readonly int[] MaxBlessingStacks =
        { 0, 0, 0, 0, 0, 0, 0, 0, 5, 7, 10, 30 };

    private static readonly float[] MoveSpeedIncreasePerLevel =
        { 0f, 0f, 0f, 0.1f, 0.05f, 0.05f, 0.05f, 0.05f, 0.1f, 0.1f, 0.1f, 0.5f };

    private static readonly float[] AttackSpeedIncreasePerLevel =
        { 0f, 0f, 0f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.025f, 0.35f };

    private static readonly float[] DodgeChanceIncreasePerLevel =
        { 0f, 0f, 0f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.4f };

    private static readonly bool[] StarTrailEnabled =
        { false, false, false, false, false, false, true, true, true, true, true, true };

    private static readonly bool[] BlessingEnabled =
        { false, false, false, false, false, false, false, false, true, true, true, true };

    private readonly List<(float endTime, int level)> blessings = new List<(float endTime, int level)>();
    private int lastLv;
    private Vector3 lastTrailPosition;
    private bool hasTrailPosition;

    public override void Passive()
    {
        base.Passive();
        Stat stat = Stat.Instance;
        if (stat == null) return;

        int level = Mathf.Clamp(resonanceLv, 0, MaxBlessingStacks.Length - 1);
        UpdateStarTrail(stat, level);
        for (int i = blessings.Count - 1; i >= 0; i--)
        {
            if (Time.time >= blessings[i].endTime) RemoveBlessing(stat, i);
        }
        while (blessings.Count > MaxBlessingStacks[level])
        {
            RemoveBlessing(stat, blessings.Count - 1);
        }
    }

    private void UpdateStarTrail(Stat stat, int level)
    {
        PlayerManager player = PlayerManager.Instance;
        if (!StarTrailEnabled[level] || player == null || player.isDead)
        {
            hasTrailPosition = false;
            return;
        }
        Vector3 position = player.transform.position;
        float width = StarTrailWidth[level] + stat.stardustWidth;
        if (!hasTrailPosition)
        {
            lastTrailPosition = position;
            hasTrailPosition = true;
            return;
        }
        Vector3 movement = position - lastTrailPosition;
        movement.y = 0f;
        float spacing = Mathf.Max(0.25f, width * 0.5f);
        if (movement.sqrMagnitude < spacing * spacing) return;
        lastTrailPosition = position;
        CombatHelper.SpawnStardustZone(position, width, StarTrailDamagePerSecond[level] + stat.stardustBaseDps,
            StarTrailDurationSeconds[level] + stat.stardustDuration);
    }

    public override void Active()
    {
        base.Active();
    }

    public override void OnAttack()
    {
        base.OnAttack();
    }

    public override void OnAttackHit()
    {
        base.OnAttackHit();
    }

    public override void LevelEffect()
    {
        base.LevelEffect();
        int level = Mathf.Clamp(resonanceLv, 0, MoveSpeedIncreasePerLevel.Length - 1);
        if (lastLv != level && Stat.Instance != null)
        {
            int firstLv = Mathf.Min(lastLv, level) + 1;
            int endLv = Mathf.Max(lastLv, level);
            float direction = level > lastLv ? 1f : -1f;
            for (int lv = firstLv; lv <= endLv; lv++)
            {
                Stat.Instance.DoEffect(StatType.MovementSpeed, MoveSpeedIncreasePerLevel[lv] * direction, 0f);
                Stat.Instance.DoEffect(StatType.AttackSpeed, AttackSpeedIncreasePerLevel[lv] * direction, 0f);
                Stat.Instance.DoEffect(StatType.DodgeRate, DodgeChanceIncreasePerLevel[lv] * direction, 0f);
            }
            lastLv = level;
        }
    }

    public void OnDodge()
    {
        Stat stat = Stat.Instance;
        int level = Mathf.Clamp(resonanceLv, 0, BlessingEnabled.Length - 1);
        if (stat == null || !BlessingEnabled[level]) return;

        Passive();
        int stacks = Mathf.Min(BlessingStacksPerDodge[level], MaxBlessingStacks[level] - blessings.Count);
        if (stacks <= 0) return;

        float endTime = Time.time + BlessingDurationSeconds[level];
        for (int i = 0; i < stacks; i++)
        {
            blessings.Add((endTime, level));
        }
        stat.DoEffect(StatType.MovementSpeed, BlessingMoveSpeedIncreasePerStack[level] * stacks, 0f);
        stat.DoEffect(StatType.AttackSpeed, BlessingAttackSpeedIncreasePerStack[level] * stacks, 0f);
    }

    private void RemoveBlessing(Stat stat, int index)
    {
        int level = blessings[index].level;
        stat.DoEffect(StatType.MovementSpeed, -BlessingMoveSpeedIncreasePerStack[level], 0f);
        stat.DoEffect(StatType.AttackSpeed, -BlessingAttackSpeedIncreasePerStack[level], 0f);
        blessings.RemoveAt(index);
    }
}
