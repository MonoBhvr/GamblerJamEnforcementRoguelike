using UnityEngine;

public class ArtificialAngelProjectile : MonoBehaviour
{
    private EnemyBase target;
    private PlayerManager player;

    public void Initialize(EnemyBase enemy, PlayerManager owner)
    {
        target = enemy;
        player = owner;
        Destroy(gameObject, 3f);
    }

    private void Update()
    {
        if (target == null || target.isDead)
        {
            var nearby = CombatHelper.FindEnemiesInRadius(transform.position, 10f);
            if (nearby.Count == 0)
            {
                Destroy(gameObject);
                return;
            }
            target = nearby[0];
        }

        Vector3 destination = target.transform.position;
        transform.position = Vector3.MoveTowards(transform.position, destination, 20f * Time.deltaTime);
        if (transform.position != destination) return;
        float damage = target.TakeDamage(new DamageContext { baseDamage = 100f, source = DamageSource.ArtificialAngel });
        if (player != null) player.Heal(damage * 0.5f, true);
        Destroy(gameObject);
    }
}
