using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StageDoor : Interaction
{
    private const string LeafName = "Door";
    private const string KnobPrefix = "Knob";

    [SerializeField] private GameObject modelPrefab;
    [SerializeField] private Transform placedModel;
    [SerializeField] private string nextScene;
    [SerializeField] private float lockedMessageDuration = 2f;

    private Transform _hinge;
    private Transform _model;
    private BoxCollider _collider;
    private Vector3 _axis;
    private float _thickness;
    private float _openSign = 1f;
    private float _openAngle = 100f;
    private float _frontDistance = 1.6f;
    private bool _used;
    private bool _risen;
    private bool _rising;
    private float _riseDepth;
    [SerializeField] private float riseDuration = 2.2f;
    private float _messageUntil;
    private Coroutine _shake;
    private IndirectSpriteActor _playerSprite;

    protected override bool CanInteract => !_used && _risen;

    protected override string PromptText
    {
        get
        {
            if (Time.time < _messageUntil)
            {
                GameManager gm = GameManager.Instance;
                int left = gm != null ? gm.EnemiesAlive : 0;
                return left + " left.";
            }
            return "[" + InteractKey + "]";
        }
    }

    private void OnDestroy()
    {
        if (_used)
            CameraOcclusionFader.Suppressed = false;
    }

    private void Awake()
    {
        if (placedModel == null && modelPrefab == null)
        {
            enabled = false;
            return;
        }

        Quaternion rotation = transform.rotation;
        transform.rotation = Quaternion.identity;
        Build(modelPrefab);
        transform.rotation = rotation;
    }

    private void Build(GameObject modelPrefab)
    {
        _model = placedModel != null ? placedModel : Instantiate(modelPrefab, transform).transform;
        _model.localPosition = Vector3.zero;
        _model.localRotation = Quaternion.identity;

        Renderer[] all = _model.GetComponentsInChildren<Renderer>();
        List<Renderer> leaf = new List<Renderer>();
        foreach (Renderer r in all)
            if (r.name == LeafName || r.name.StartsWith(KnobPrefix))
                leaf.Add(r);
        if (leaf.Count == 0)
            leaf.AddRange(all);

        Bounds total = Combine(all);
        _model.position += new Vector3(transform.position.x - total.center.x, transform.position.y - total.min.y,
            transform.position.z - total.center.z);

        Bounds leafBounds = Combine(leaf);
        Vector3 size = leafBounds.size;
        bool thinX = size.x < size.z;
        _axis = thinX ? Vector3.right : Vector3.forward;
        Vector3 widthAxis = thinX ? Vector3.forward : Vector3.right;
        _thickness = thinX ? size.x : size.z;
        float width = thinX ? size.z : size.x;

        _hinge = new GameObject("Hinge").transform;
        _hinge.SetParent(transform, true);
        _hinge.position = leafBounds.center - widthAxis * (width * 0.5f);
        foreach (Renderer r in leaf)
            r.transform.SetParent(_hinge, true);
        _riseDepth = leafBounds.size.y + 0.15f;
        _hinge.position += Vector3.down * _riseDepth;

        GameObject voidBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
        voidBox.name = "Void";
        Destroy(voidBox.GetComponent<Collider>());
        voidBox.transform.SetParent(transform, true);
        float depth = Mathf.Max(_thickness, 0.1f);
        voidBox.transform.position = leafBounds.center - _axis * depth;
        voidBox.transform.localScale = thinX
            ? new Vector3(depth * 2f, size.y, width)
            : new Vector3(width, size.y, depth * 2f);
        Renderer voidRenderer = voidBox.GetComponent<Renderer>();
        voidRenderer.sharedMaterial = BlackMaterial(leaf[0].sharedMaterial);
        voidRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        voidRenderer.receiveShadows = false;

        Vector3 freeEdge = transform.TransformDirection(widthAxis);
        Vector3 front = transform.TransformDirection(_axis);
        _openSign = Vector3.Dot(Quaternion.AngleAxis(90f, Vector3.up) * freeEdge, front) >= 0f ? 1f : -1f;

        _collider = gameObject.AddComponent<BoxCollider>();
        _collider.center = total.center - transform.position;
        _collider.size = total.size;
        _frontDistance = _thickness * 0.5f + 1.6f;
    }

    private static Bounds Combine(IList<Renderer> renderers)
    {
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Count; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static Material BlackMaterial(Material source)
    {
        Material material = new Material(source);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.black);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.black);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", null);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", null);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        return material;
    }

    protected override void Update()
    {
        base.Update();
        if (_risen || _rising || _hinge == null)
            return;

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsStageCleared)
            StartCoroutine(Rise());
    }

    private IEnumerator Rise()
    {
        _rising = true;
        Vector3 start = _hinge.position;
        Vector3 end = start + Vector3.up * _riseDepth;
        for (float t = 0f; t < riseDuration; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / riseDuration);
            k = 1f - (1f - k) * (1f - k);
            _hinge.position = Vector3.Lerp(start, end, k);
            yield return null;
        }
        _hinge.position = end;
        _risen = true;
        _rising = false;
    }

    protected override void Interact()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || _used)
            return;

        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsStageCleared)
        {
            _messageUntil = Time.time + lockedMessageDuration;
            if (_shake != null)
                StopCoroutine(_shake);
            _shake = StartCoroutine(Shake(0.5f));
            return;
        }

        _used = true;
        StartCoroutine(EnterRoutine(player));
    }

    private IEnumerator EnterRoutine(PlayerManager player)
    {
        _collider.enabled = false;
        CameraOcclusionFader.Suppressed = true;
        player.SetControlLocked(true);
        _playerSprite = player.GetComponent<IndirectSpriteActor>();
        float spriteScale = _playerSprite != null ? _playerSprite.scale : 1f;

        Vector3 front = transform.TransformDirection(_axis);
        Vector3 origin = transform.position;
        float y = player.transform.position.y;

        Vector3 frontPoint = origin + front * _frontDistance;
        frontPoint.y = y;
        yield return Walk(player, frontPoint, 6f, null, 0f);
        player.DriveScripted(-front);
        player.DriveScripted(Vector3.zero);

        yield return SwingHinge(0f, _openAngle * _openSign, 0.9f, true);
        yield return new WaitForSeconds(0.25f);

        Vector3 insidePoint = origin - front * (_thickness * 0.5f + 0.7f);
        insidePoint.y = y;
        yield return Walk(player, insidePoint, 3.2f, _playerSprite, spriteScale);

        yield return SwingHinge(_openAngle * _openSign, 0f, 0.6f, false);
        yield return new WaitForSeconds(0.45f);

        if (GameManager.Instance != null)
            GameManager.Instance.AdvanceStage(nextScene);
    }

    private IEnumerator Shake(float duration)
    {
        Vector3 basePosition = transform.position;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float fade = 1f - t / duration;
            transform.position = basePosition + transform.right * (Mathf.Sin(t * 70f) * 0.06f * fade);
            yield return null;
        }
        transform.position = basePosition;
        _shake = null;
    }

    private IEnumerator Walk(PlayerManager player, Vector3 target, float speed, IndirectSpriteActor shrink, float fullScale)
    {
        Transform t = player.transform;
        Vector3 start = t.position;
        Vector3 delta = target - start;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 0.01f)
            yield break;

        Vector3 direction = delta / distance;
        float duration = distance / speed;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float k = time / duration;
            Vector3 position = Vector3.Lerp(start, target, k);
            position.y = t.position.y;
            t.position = position;
            player.DriveScripted(direction * speed);
            if (shrink != null)
                shrink.scale = fullScale * Mathf.Clamp01(1f - (k - 0.55f) / 0.45f);
            yield return null;
        }

        Vector3 end = target;
        end.y = t.position.y;
        t.position = end;
        player.DriveScripted(Vector3.zero);
        if (shrink != null)
            shrink.scale = 0f;
    }

    private IEnumerator SwingHinge(float from, float to, float duration, bool easeOut)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / duration);
            k = easeOut ? 1f - (1f - k) * (1f - k) : k * k;
            _hinge.localRotation = Quaternion.AngleAxis(Mathf.Lerp(from, to, k), Vector3.up);
            yield return null;
        }
        _hinge.localRotation = Quaternion.AngleAxis(to, Vector3.up);
    }
}
