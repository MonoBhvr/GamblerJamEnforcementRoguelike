using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class DroppedItem : MonoBehaviour
{
    [System.Serializable]
    public struct RarityStyle
    {
        public Color color;
        public float lightIntensity;
        public float lightRange;
        public float glowSize;
        public float trailTime;
        public float trailWidth;
    }

    public ItemSO item;

    public Transform visual;
    public Light glowLight;
    public TrailRenderer trail;
    public SphereCollider solidCollider;
    public SphereCollider pickupTrigger;

    public float pickupDelay = 0.6f;
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.4f;
    public float hoverHeight = 0.55f;
    public float iconSize = 0.55f;

    public Vector2 launchHeightRange = new Vector2(0.8f, 1.2f);
    public Vector2 launchHorizontalSpeedRange = new Vector2(0.5f, 1.2f);

    public int landingAttempts = 12;
    public float landingProbeRadius = 0.25f;
    public float minGroundNormalY = 0.75f;
    public float maxLandingDrop = 3f;
    public LayerMask landingObstacleMask = ~0;

    public RarityStyle[] styles =
    {
        new RarityStyle { color = new Color(0.78f, 0.8f, 0.85f), lightIntensity = 0.6f, lightRange = 3f, glowSize = 0.7f, trailTime = 0.25f, trailWidth = 0.18f },
        new RarityStyle { color = new Color(0.25f, 0.55f, 1f), lightIntensity = 1.1f, lightRange = 4f, glowSize = 0.85f, trailTime = 0.4f, trailWidth = 0.24f },
        new RarityStyle { color = new Color(0.72f, 0.3f, 1f), lightIntensity = 1.6f, lightRange = 5f, glowSize = 1f, trailTime = 0.6f, trailWidth = 0.3f },
        new RarityStyle { color = new Color(1f, 0.72f, 0.15f), lightIntensity = 2.2f, lightRange = 6.5f, glowSize = 1.2f, trailTime = 0.9f, trailWidth = 0.38f }
    };

    private Rigidbody _rb;
    private Material _glowMaterial;
    private Material _trailMaterial;
    private Camera _camera;
    private float _spawnTime;
    private float _bobOffset;
    private bool _collected;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int TrailId = Shader.PropertyToID("_Trail");

    public static DroppedItem Spawn(DroppedItem prefab, ItemSO item, Vector3 position)
    {
        if (prefab == null || item == null) return null;

        DroppedItem drop = Instantiate(prefab, position, Quaternion.identity);
        drop.Setup(item);
        drop.Launch();
        return drop;
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _bobOffset = Random.value * Mathf.PI * 2f;
    }

    private static readonly System.Collections.Generic.List<DroppedItem> Instances = new System.Collections.Generic.List<DroppedItem>();

    private void OnEnable()
    {
        Instances.Add(this);
    }

    private void OnDisable()
    {
        Instances.Remove(this);
    }

    private void Start()
    {
        _spawnTime = Time.time;
        IgnorePlayerCollision();
        IgnoreOtherDrops();
    }

    private void IgnoreOtherDrops()
    {
        if (solidCollider == null) return;

        for (int i = 0; i < Instances.Count; i++)
        {
            DroppedItem other = Instances[i];
            if (other == this || other.solidCollider == null) continue;
            Physics.IgnoreCollision(solidCollider, other.solidCollider, true);
        }
    }

    public void Setup(ItemSO source)
    {
        item = source;
        ApplyStyle(source.rarity);
        ApplyIcon(source.icon);
    }

    private void Launch()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();

        float gravity = Mathf.Abs(Physics.gravity.y);
        Vector3 start = transform.position;
        Vector3 velocity = Vector3.zero;
        bool found = false;

        for (int i = 0; i < Mathf.Max(1, landingAttempts) && !found; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float height = Random.Range(launchHeightRange.x, launchHeightRange.y);
            float upSpeed = Mathf.Sqrt(2f * gravity * height);
            float sideSpeed = Random.Range(launchHorizontalSpeedRange.x, launchHorizontalSpeedRange.y);
            Vector3 candidate = new Vector3(dir.x * sideSpeed, upSpeed, dir.y * sideSpeed);

            if (IsSafeLanding(start, candidate, gravity))
            {
                velocity = candidate;
                found = true;
            }
        }

        if (!found)
            velocity = new Vector3(0f, Mathf.Sqrt(2f * gravity * launchHeightRange.x), 0f);

        _rb.linearDamping = 0f;
        _rb.linearVelocity = velocity;
    }

    private bool IsSafeLanding(Vector3 start, Vector3 velocity, float gravity)
    {
        float groundY = start.y;
        Vector3 landing = start;

        for (int i = 0; i < 2; i++)
        {
            float drop = Mathf.Max(0f, start.y - groundY);
            float t = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * gravity * drop)) / gravity;
            landing = new Vector3(start.x + velocity.x * t, groundY, start.z + velocity.z * t);

            Vector3 origin = new Vector3(landing.x, start.y + launchHeightRange.y + 1f, landing.z);
            float castDistance = origin.y - start.y + maxLandingDrop + 1f;
            if (!Physics.SphereCast(origin, landingProbeRadius, Vector3.down, out RaycastHit hit, castDistance, landingObstacleMask, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.collider.transform.root == transform.root || hit.collider.attachedRigidbody != null)
                return false;
            if (hit.normal.y < minGroundNormalY)
                return false;

            groundY = hit.point.y;
            if (start.y - groundY > maxLandingDrop)
                return false;
        }

        float apexT = velocity.y / gravity;
        Vector3 apex = start + new Vector3(velocity.x * apexT, velocity.y * apexT - 0.5f * gravity * apexT * apexT, velocity.z * apexT);
        Vector3 end = new Vector3(landing.x, landing.y + landingProbeRadius, landing.z);

        if (Physics.Linecast(start, apex, out RaycastHit h1, landingObstacleMask, QueryTriggerInteraction.Ignore) && h1.collider.transform.root != transform.root)
            return false;
        if (Physics.Linecast(apex, end, out RaycastHit h2, landingObstacleMask, QueryTriggerInteraction.Ignore) && h2.collider.transform.root != transform.root)
            return false;

        return true;
    }

    private void ApplyStyle(Rarity rarity)
    {
        int index = Mathf.Clamp((int)rarity, 0, styles.Length - 1);
        RarityStyle style = styles[index];

        Shader shader = Resources.Load<Shader>("DroppedItemGlow");
        if (shader == null) shader = Shader.Find("Enforcement/DroppedItemGlow");

        if (shader != null && visual != null)
        {
            MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
            _glowMaterial = new Material(shader);
            _glowMaterial.SetColor(ColorId, style.color);
            renderer.sharedMaterial = _glowMaterial;
            visual.localScale = Vector3.one * style.glowSize;

            if (trail != null)
            {
                _trailMaterial = new Material(shader);
                _trailMaterial.SetColor(ColorId, style.color);
                _trailMaterial.SetFloat(TrailId, 1f);
                trail.sharedMaterial = _trailMaterial;
            }
        }

        if (trail != null)
        {
            trail.time = style.trailTime;
            trail.widthMultiplier = style.trailWidth;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.Clear();
        }

        if (glowLight != null)
        {
            glowLight.color = style.color;
            glowLight.intensity = style.lightIntensity;
            glowLight.range = style.lightRange;
        }
    }

    private void ApplyIcon(Sprite icon)
    {
        if (icon == null || visual == null) return;

        GameObject iconObject = new GameObject("Icon");
        iconObject.transform.SetParent(visual, false);

        Bounds bounds = icon.bounds;
        float maxDim = Mathf.Max(bounds.size.x, bounds.size.y);
        float parentScale = Mathf.Max(visual.localScale.x, 0.0001f);
        float scale = iconSize / (parentScale * Mathf.Max(maxDim, 0.0001f));

        iconObject.transform.localScale = Vector3.one * scale;
        iconObject.transform.localPosition = new Vector3(-bounds.center.x * scale, -bounds.center.y * scale, -0.01f);

        SpriteRenderer spriteRenderer = iconObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = icon;
        spriteRenderer.sortingOrder = 1;
        spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spriteRenderer.receiveShadows = false;
    }

    private void IgnorePlayerCollision()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || solidCollider == null) return;

        Collider[] colliders = player.GetComponentsInChildren<Collider>();
        for (int i = 0; i < colliders.Length; i++)
            Physics.IgnoreCollision(solidCollider, colliders[i], true);
    }

    private void LateUpdate()
    {
        if (visual == null) return;

        if (_camera == null) _camera = Camera.main;
        if (_camera != null) visual.rotation = _camera.transform.rotation;

        float bob = Mathf.Sin(Time.time * bobSpeed + _bobOffset) * bobHeight;
        Vector3 local = visual.localPosition;
        local.y = hoverHeight + bob;
        visual.localPosition = local;
    }

    private void OnTriggerStay(Collider other)
    {
        TryCollect(other);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider other)
    {
        if (_collected || Time.time - _spawnTime < pickupDelay) return;

        PlayerManager player = other.GetComponentInParent<PlayerManager>();
        if (player == null || player.isDead) return;

        _collected = true;
        if (ItemInventory.Instance != null) ItemInventory.Instance.AddItem(item);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_glowMaterial != null) Destroy(_glowMaterial);
        if (_trailMaterial != null) Destroy(_trailMaterial);
    }
}
