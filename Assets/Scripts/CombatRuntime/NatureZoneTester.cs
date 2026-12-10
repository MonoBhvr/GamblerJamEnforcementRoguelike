using UnityEngine;

public class NatureZoneTester : MonoBehaviour
{
    public float initialRadius = 2f;
    public float expandStep = 1f;
    public float maxRadius = 30f;
    public KeyCode createKey = KeyCode.G;
    public KeyCode expandKey = KeyCode.H;
    public KeyCode resetKey = KeyCode.J;
    public KeyCode spawnBlossomKey = KeyCode.Return;
    public bool createOnStart = true;

    private NatureZone _zone;

    private void Start()
    {
        if (createOnStart) Create();
    }

    private void Update()
    {
        if (Input.GetKeyDown(createKey)) Create();
        if (Input.GetKeyDown(resetKey) && _zone != null) Destroy(_zone.gameObject);
        else if (Input.GetKeyDown(spawnBlossomKey) && _zone != null)
        {
            CombatHelper.SpawnSanguineBlossom(_zone.GetRandomPointInside());
        }

        if (Input.GetKey(expandKey) && _zone != null)
        {
            _zone.radius = Mathf.Min(maxRadius, _zone.radius + expandStep * Time.deltaTime * 4f);
        }
    }

    private void Create()
    {
        if (_zone != null) Destroy(_zone.gameObject);
        GameObject go = new GameObject("NatureZone (Test)");
        go.transform.position = transform.position;
        _zone = go.AddComponent<NatureZone>();
        _zone.Initialize(null, initialRadius, 0f, float.PositiveInfinity);
    }
}
