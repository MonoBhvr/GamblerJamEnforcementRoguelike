using UnityEngine;

public class BossSpawnPoint : MonoBehaviour
{
    public SpriteBoss bossPrefab;
    public bool spawnOnStart = true;

    private SpriteBoss _spawned;

    private void Start()
    {
        if (spawnOnStart) Spawn();
    }

    public SpriteBoss Spawn()
    {
        if (bossPrefab == null || (_spawned != null && !_spawned.isDead)) return _spawned;
        _spawned = Instantiate(bossPrefab, transform.position, Quaternion.identity);
        return _spawned;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, 1f);
    }
}
