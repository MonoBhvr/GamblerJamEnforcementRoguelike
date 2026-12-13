using UnityEngine;

public class CyberDroneAttack : DroneAttack
{
    private static GameObject _projectileTemplate;
    private static Sprite _boltSprite;

    [SerializeField] private float projectileSpeed = 16f;
    [SerializeField] private float projectileLifetime = 1.6f;
    [SerializeField] private float projectileHitRadius = 0.35f;
    [SerializeField] private float projectileHeight = 0f;
    [SerializeField] private float damageMultiplier = 0.5f;
    [SerializeField] private float muzzleDistance = 0.4f;
    [SerializeField] private Color projectileColor = new Color(0.25f, 0.75f, 1f, 1f);

    private ProjectileAttackData _data;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _projectileTemplate = null;
        _boltSprite = null;
    }

    protected override void Attack(PlayerManager player, Vector3 direction)
    {
        if (_data == null)
        {
            _data = new ProjectileAttackData
            {
                prefab = GetProjectileTemplate(projectileColor),
                count = 1,
                speed = projectileSpeed,
                lifetime = projectileLifetime,
                hitRadius = projectileHitRadius,
                pierce = 0
            };
        }

        Vector3 origin = transform.position + direction * muzzleDistance;
        origin.y = player.transform.position.y + projectileHeight;

        float multiplier = damageMultiplier;
        Color color = projectileColor;
        CombatProjectile.Spawn(_data, origin, direction, CombatTeam.Player, 0,
            (enemy, shot) => player.HitEnemy(enemy, multiplier, 1f), null, player.RollDamage(multiplier, 1f),
            position => DroneEffects.Impact(position, color));
        DroneEffects.Muzzle(origin, direction, color);
    }

    private static GameObject GetProjectileTemplate(Color color)
    {
        if (_projectileTemplate != null) return _projectileTemplate;

        Sprite bolt = GetBoltSprite();
        Material material = DroneEffects.CreateGlowMaterial(null);

        _projectileTemplate = new GameObject("CyberProjectileTemplate");
        _projectileTemplate.SetActive(false);
        DontDestroyOnLoad(_projectileTemplate);
        _projectileTemplate.AddComponent<CombatProjectile>();

        CreateLayer("Outer", bolt, material, new Color(color.r, color.g, color.b, 0.9f), new Vector2(0.2f, 0.5f), 0);
        CreateLayer("Inner", bolt, material, Color.Lerp(color, Color.white, 0.9f), new Vector2(0.08f, 0.44f), 1);
        return _projectileTemplate;
    }

    private static void CreateLayer(string layerName, Sprite sprite, Material material, Color color, Vector2 scale, int order)
    {
        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(_projectileTemplate.transform, false);
        layer.transform.localRotation = FlatRotation;
        layer.transform.localScale = new Vector3(scale.x, scale.y, 1f);

        SpriteRenderer renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        renderer.sharedMaterial = material;
    }

    private static Sprite GetBoltSprite()
    {
        if (_boltSprite != null) return _boltSprite;

        const int width = 16;
        const int height = 64;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            float half = Mathf.Lerp(0.25f, 1f, v);
            if (v > 0.85f)
                half *= Mathf.Sqrt(Mathf.Max(0f, 1f - (v - 0.85f) / 0.15f));
            for (int x = 0; x < width; x++)
            {
                float across = Mathf.Abs((x + 0.5f) / width * 2f - 1f);
                float alpha = Mathf.Clamp01((half - across) * width * 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        _boltSprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.85f), width);
        return _boltSprite;
    }
}
