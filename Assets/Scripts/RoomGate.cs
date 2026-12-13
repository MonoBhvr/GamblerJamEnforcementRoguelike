using UnityEngine;

public class RoomGate : MonoBehaviour
{
    [SerializeField] private Vector3 size = new Vector3(4f, 4.5f, 0.6f);
    [SerializeField] private Color color = new Color(0.16f, 0.13f, 0.12f, 1f);
    [SerializeField] private float travelTime = 0.45f;

    private Transform _slab;
    private BoxCollider _collider;
    private float _amount;
    private bool _closed;

    public bool IsClosed => _closed;

    private void Awake()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Slab";
        _slab = cube.transform;
        _slab.SetParent(transform, false);
        _slab.localScale = size;
        _collider = cube.GetComponent<BoxCollider>();
        _collider.enabled = false;

        Renderer slabRenderer = cube.GetComponent<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        slabRenderer.SetPropertyBlock(block);
        slabRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        slabRenderer.receiveShadows = false;

        Apply();
    }

    public void SetClosed(bool closed)
    {
        _closed = closed;
        if (closed)
            _collider.enabled = true;
    }

    private void Update()
    {
        float target = _closed ? 1f : 0f;
        if (Mathf.Approximately(_amount, target))
            return;

        _amount = Mathf.MoveTowards(_amount, target, Time.deltaTime / Mathf.Max(0.05f, travelTime));
        Apply();
        if (!_closed && _amount <= 0f)
            _collider.enabled = false;
    }

    private void Apply()
    {
        _slab.localPosition = new Vector3(0f, size.y * (_amount - 0.5f), 0f);
        _slab.gameObject.SetActive(_amount > 0.001f || _closed);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, size.y * 0.5f, 0f), size);
    }
}
