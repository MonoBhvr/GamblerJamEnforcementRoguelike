using UnityEngine;
using UnityEngine.UI;

public class BossHealthBar : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Image fill;
    [SerializeField] private BossBase boss;

    private void Update()
    {
        if (boss == null || boss.isDead || !boss.isActiveAndEnabled) boss = FindBoss();

        bool visible = boss != null;
        if (background != null) background.enabled = visible;
        if (fill == null) return;

        fill.enabled = visible;
        if (visible) fill.fillAmount = boss.maxHp > 0f ? Mathf.Clamp01(boss.hp / boss.maxHp) : 0f;
    }

    private static BossBase FindBoss()
    {
        var enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] is BossBase found && !found.isDead) return found;
        }
        return null;
    }
}
