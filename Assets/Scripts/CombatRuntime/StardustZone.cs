using System.Collections.Generic;
using UnityEngine;

public class StardustZone : MonoBehaviour
{
    public float radius;
    public float damagePerSecond;
    public float endTime;

    private float _nextTickTime;

    public void Initialize(float width, float dps, float duration)
    {
        radius = Mathf.Max(0.25f, width * 0.5f);
        damagePerSecond = dps;
        endTime = Time.time + duration;
        _nextTickTime = Time.time + 0.5f;
    }

    private void Update()
    {
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        if (Time.time < _nextTickTime) return;
        _nextTickTime = Time.time + 0.5f;

        List<EnemyBase> targets = CombatHelper.FindEnemiesInRadius(transform.position, radius);
        Stat stat = Stat.Instance;
        SHOCK shock = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<SHOCK>() : null;
        FREEZE freeze = ResonanceManager.Instance != null ? ResonanceManager.Instance.GetResonance<FREEZE>() : null;

        for (int i = 0; i < targets.Count; i++)
        {
            EnemyBase enemy = targets[i];
            if (enemy == null || enemy.isDead) continue;

            float dealt = enemy.TakeDamage(new DamageContext
            {
                target = enemy,
                baseDamage = damagePerSecond * 0.5f,
                source = DamageSource.Stardust
            });

            if (dealt <= 0f || stat == null) continue;

            if (stat.stardustShockStackOnHit > 0f && shock != null)
            {
                shock.AddShockStacks(enemy, Mathf.RoundToInt(stat.stardustShockStackOnHit));
            }
            if (stat.stardustChillStackOnHit > 0f && freeze != null)
            {
                freeze.AddChillStacks(enemy, Mathf.RoundToInt(stat.stardustChillStackOnHit));
            }
        }
    }
}
