using System.Collections.Generic;
using UnityEngine;

public static class CombatHelper
{
    private const float EnemyCellSize = 4f;
    private const float EnemyCellMargin = 1f;
    private static readonly Dictionary<long, List<EnemyBase>> EnemyCells = new Dictionary<long, List<EnemyBase>>();
    private static readonly Stack<List<EnemyBase>> EnemyCellPool = new Stack<List<EnemyBase>>();
    private static int _enemyCellFrame = -1;
    private static int _enemyCellCount = -1;

    private static long EnemyCellKey(int x, int z) => ((long)x << 32) ^ (uint)z;

    private static void RebuildEnemyCells()
    {
        foreach (KeyValuePair<long, List<EnemyBase>> pair in EnemyCells)
        {
            pair.Value.Clear();
            EnemyCellPool.Push(pair.Value);
        }
        EnemyCells.Clear();

        List<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase enemy = all[i];
            if (enemy == null || enemy.isDead) continue;

            Vector3 position = enemy.transform.position;
            long key = EnemyCellKey(Mathf.FloorToInt(position.x / EnemyCellSize), Mathf.FloorToInt(position.z / EnemyCellSize));
            if (!EnemyCells.TryGetValue(key, out List<EnemyBase> cell))
            {
                cell = EnemyCellPool.Count > 0 ? EnemyCellPool.Pop() : new List<EnemyBase>();
                EnemyCells.Add(key, cell);
            }
            cell.Add(enemy);
        }

        _enemyCellFrame = Time.frameCount;
        _enemyCellCount = all.Count;
    }

    public static void FindEnemiesInRadius(Vector3 center, float radius, List<EnemyBase> results)
    {
        results.Clear();
        if (_enemyCellFrame != Time.frameCount || _enemyCellCount != EnemyBase.ActiveEnemies.Count)
            RebuildEnemyCells();

        float reach = radius + EnemyCellMargin;
        int minX = Mathf.FloorToInt((center.x - reach) / EnemyCellSize);
        int maxX = Mathf.FloorToInt((center.x + reach) / EnemyCellSize);
        int minZ = Mathf.FloorToInt((center.z - reach) / EnemyCellSize);
        int maxZ = Mathf.FloorToInt((center.z + reach) / EnemyCellSize);
        float sqrRadius = radius * radius;

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!EnemyCells.TryGetValue(EnemyCellKey(x, z), out List<EnemyBase> cell)) continue;

                for (int i = 0; i < cell.Count; i++)
                {
                    EnemyBase enemy = cell[i];
                    if (enemy == null || enemy.isDead) continue;

                    Vector3 delta = enemy.transform.position - center;
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= sqrRadius) results.Add(enemy);
                }
            }
        }
    }

    public static List<EnemyBase> FindEnemiesInRadius(Vector3 center, float radius)
    {
        List<EnemyBase> result = new List<EnemyBase>();
        FindEnemiesInRadius(center, radius, result);
        return result;
    }

    public static void SpawnStardustZone(Vector3 position, float width, float dps, float duration)
    {
        GameObject go = new GameObject("StardustZone");
        go.transform.position = position;
        StardustZone zone = go.AddComponent<StardustZone>();
        zone.Initialize(width, dps, duration);
    }

    public static void SpawnSanguineBlossom(Vector3 position)
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null)
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(2f, 4f);
                Vector3 candidate = player.transform.position
                    + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!IsInsideAnyNatureZone(candidate)) continue;

                position = candidate;
                break;
            }
        }

        GameObject go = new GameObject("SanguineBlossom");
        go.transform.position = FindBlossomGround(position);
        go.AddComponent<SanguineBlossomPickup>().Grow();
    }

    private static bool IsInsideAnyNatureZone(Vector3 position)
    {
        foreach (NatureZone zone in NatureZone.ActiveZones)
        {
            if (zone != null && zone.Contains(position)) return true;
        }

        return false;
    }

    private static Vector3 FindBlossomGround(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * 8f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 24f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance >= closest || hit.normal.y < 0.5f) continue;
            if (hit.collider.GetComponentInParent<PlayerManager>() != null ||
                hit.collider.GetComponentInParent<EnemyBase>() != null) continue;

            closest = hit.distance;
            position.y = hit.point.y;
        }

        return position + Vector3.up * 0.02f;
    }

    public static void ApplyBleed(EnemyBase enemy, float dps, float duration, StatusSource source = StatusSource.Generic)
    {
        if (enemy == null || enemy.isDead) return;

        enemy.ApplyBleed(dps, duration, source);
    }

    public static NatureZone GetContainingNatureZone(Vector3 position)
    {
        for (int i = 0; i < NatureZone.ActiveZones.Count; i++)
        {
            NatureZone zone = NatureZone.ActiveZones[i];
            if (zone != null && zone.Contains(position)) return zone;
        }
        return null;
    }
}
