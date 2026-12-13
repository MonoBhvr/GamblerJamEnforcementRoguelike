using UnityEngine;

public sealed class EnemySpawnZone : MonoBehaviour
{
    [Min(0.1f)] public float radius = 6f;
    [Min(0)] public int count = 20;
    public uint seed;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 1f);
        Vector3 center = transform.position;
        const int segments = 48;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}
