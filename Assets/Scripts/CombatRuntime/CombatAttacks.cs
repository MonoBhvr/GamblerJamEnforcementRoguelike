using System;
using System.Collections.Generic;
using UnityEngine;

public static class CombatAttacks
{
    public const float PlayerHitRadius = 0.4f;
    public const float PlayerHitHeight = 1.5f;

    public static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    public static float SegmentDistanceXZ(Vector3 start, Vector3 end, Vector3 point)
    {
        float sx = start.x, sz = start.z;
        float dx = end.x - sx, dz = end.z - sz;
        float lengthSq = dx * dx + dz * dz;
        float t = lengthSq > 0f ? Mathf.Clamp01(((point.x - sx) * dx + (point.z - sz) * dz) / lengthSq) : 0f;
        float px = sx + dx * t - point.x;
        float pz = sz + dz * t - point.z;
        return Mathf.Sqrt(px * px + pz * pz);
    }

    public static bool IsInArc(Vector3 origin, Vector3 forward, Vector3 point, float radius, float arcAngle)
    {
        Vector3 offset = point - origin;
        offset.y = 0f;
        if (offset.sqrMagnitude > radius * radius) return false;
        if (arcAngle >= 360f || offset.sqrMagnitude <= 0.0001f) return true;
        return Vector3.Angle(forward, offset) <= arcAngle * 0.5f;
    }

    public static bool IsPlayerInMelee(Vector3 origin, Vector3 forward, MeleeAttackData data, PlayerManager player)
    {
        if (player == null || player.isDead) return false;
        return IsInArc(origin, forward, player.transform.position, data.radius + PlayerHitRadius, data.arcAngle);
    }

    public static void FindEnemiesInArc(Vector3 origin, Vector3 forward, float radius, float arcAngle,
        List<EnemyBase> results)
    {
        CombatHelper.FindEnemiesInRadius(origin, radius, results);
        if (arcAngle >= 360f) return;

        for (int i = results.Count - 1; i >= 0; i--)
        {
            if (!IsInArc(origin, forward, results[i].transform.position, radius, arcAngle))
                results.RemoveAt(i);
        }
    }

    public static EnemyBase FindNearestEnemy(Vector3 origin, float radius, List<EnemyBase> buffer)
    {
        CombatHelper.FindEnemiesInRadius(origin, radius, buffer);
        EnemyBase nearest = null;
        float best = float.PositiveInfinity;
        for (int i = 0; i < buffer.Count; i++)
        {
            Vector3 delta = buffer[i].transform.position - origin;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr >= best) continue;
            best = sqr;
            nearest = buffer[i];
        }
        return nearest;
    }

    public static int FireProjectiles(ProjectileAttackData data, int extraCount, Vector3 origin, Vector3 aim,
        int volleyIndex, CombatTeam team, Action<EnemyBase, int> onEnemyHit, Action<PlayerManager> onPlayerHit)
    {
        int count = Mathf.Max(1, data.count + extraCount);
        Vector3 forward = Flatten(aim);
        float spiral = data.spiralStep * volleyIndex;
        origin.y += data.spawnHeight;

        for (int i = 0; i < count; i++)
        {
            float angle = spiral;
            if (data.pattern == ProjectilePattern.Ring)
                angle += 360f / count * i;
            else if (count > 1)
                angle += Mathf.Lerp(-data.spreadAngle * 0.5f, data.spreadAngle * 0.5f, i / (float)(count - 1));

            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            CombatProjectile.Spawn(data, origin, direction, team, i, onEnemyHit, onPlayerHit);
        }

        return count;
    }
}
