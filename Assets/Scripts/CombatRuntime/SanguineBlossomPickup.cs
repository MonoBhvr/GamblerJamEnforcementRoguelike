using UnityEngine;

public class SanguineBlossomPickup : MonoBehaviour
{
    public float pickupRadius = 1.25f;
    public float healRatio = 0.15f;
    public float buffDuration = 5f;
    public float lifeStealBonus = 0.3f;
    public float atkBonus = 0.1f;
    public float shrinkDuration = 0.4f;

    private SanguineBlossomVisual _visual;
    private bool _collected;
    private float _shrinkTime;
    private Vector3 _startScale;

    internal void Grow()
    {
        _visual = gameObject.AddComponent<SanguineBlossomVisual>();
    }

    private void Update()
    {
        if (_collected)
        {
            UpdateShrink();
            return;
        }

        if (_visual != null && !_visual.IsBloomed) return;

        PlayerManager player = PlayerManager.Instance;
        if (player == null || player.isDead) return;

        Vector3 delta = player.transform.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > pickupRadius * pickupRadius) return;

        player.Heal(player.maxHp * healRatio, false);
        if (BuffController.Instance != null)
        {
            BuffController.Instance.AddBuff("SanguineBlossom_LS", StatType.LifeSteal, lifeStealBonus, buffDuration);
            BuffController.Instance.AddBuff("SanguineBlossom_Atk", StatType.Atk, atkBonus, buffDuration);
        }

        if (_visual != null && _visual.TryReleaseBerry(out Mesh mesh, out Material material,
                out Vector3 position, out float scale))
            SanguineBlossomOrbs.Spawn(mesh, material, position, scale);

        _collected = true;
        _startScale = transform.localScale;
    }

    private void UpdateShrink()
    {
        _shrinkTime += Time.deltaTime;
        float t = Mathf.Clamp01(_shrinkTime / shrinkDuration);
        transform.localScale = _startScale * (1f - t * t);
        if (t >= 1f) Destroy(gameObject);
    }
}
