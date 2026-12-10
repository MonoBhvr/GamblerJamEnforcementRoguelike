using UnityEngine;
using UnityEngine.Rendering;

internal sealed class SanguineBlossomOrbs : MonoBehaviour
{
    private const int Count = 5;
    private const float ScatterTime = 0.5f;
    private const float HomingStagger = 0.07f;
    private const float HomingStartSpeed = 1.5f;
    private const float HomingAcceleration = 150f;
    private const float HomingSteering = 12f;
    private const float TargetHeight = 1f;
    private const float ArriveDistance = 0.15f;
    private static readonly Vector3 OrbShape = new Vector3(0.88f, 0.88f, 1.25f);
    private static readonly Color Glow = new Color(1.25f, 0.06f, 0.1f, 1f);

    private const float LightRange = 4.5f;
    private const float LightIntensity = 3f;

    private Light _light;
    private Mesh _mesh;
    private Material _material;
    private float _baseScale;
    private readonly Transform[] _orbs = new Transform[Count];
    private readonly Vector3[] _origins = new Vector3[Count];
    private readonly Vector3[] _scatterTargets = new Vector3[Count];
    private readonly Vector3[] _velocities = new Vector3[Count];
    private readonly bool[] _homing = new bool[Count];
    private readonly float[] _homingTime = new float[Count];
    private readonly float[] _homingStartDistance = new float[Count];
    private float _time;
    private int _alive;

    internal static void Spawn(Mesh mesh, Material material, Vector3 position, float scale)
    {
        var go = new GameObject("SanguineBlossomOrbs");
        go.AddComponent<SanguineBlossomOrbs>().Initialize(mesh, material, position, scale);
    }

    private void Initialize(Mesh mesh, Material material, Vector3 position, float scale)
    {
        _mesh = mesh;
        _material = material;
        _material.SetColor("_Emission", Glow);
        _baseScale = scale * 1.15f;
        _alive = Count;

        var lightObject = new GameObject("OrbLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.position = position;
        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = new Color(1f, 0.08f, 0.1f);
        _light.range = LightRange;
        _light.intensity = LightIntensity;
        _light.shadows = LightShadows.None;

        float angleOffset = Random.Range(0f, 360f);
        for (int i = 0; i < Count; i++)
        {
            var orb = new GameObject("Orb");
            orb.transform.SetParent(transform, false);
            orb.transform.position = position;
            orb.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = orb.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.On;

            float angle = (angleOffset + i * (360f / Count) + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            float radius = Random.Range(1.1f, 1.9f);
            _orbs[i] = orb.transform;
            _origins[i] = position;
            _scatterTargets[i] = position + new Vector3(Mathf.Cos(angle) * radius,
                Random.Range(0.3f, 1.0f), Mathf.Sin(angle) * radius);
            Orient(_orbs[i], _scatterTargets[i] - position, 1f);
        }
    }

    private void Orient(Transform orb, Vector3 direction, float shrink)
    {
        if (direction.sqrMagnitude > 0.0001f) orb.rotation = Quaternion.LookRotation(direction.normalized);
        orb.localScale = Vector3.Scale(OrbShape, Vector3.one * (_baseScale * shrink));
    }

    private void Update()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null)
        {
            Destroy(gameObject);
            return;
        }

        float dt = Time.deltaTime;
        _time += dt;
        Vector3 target = player.transform.position + Vector3.up * TargetHeight;

        for (int i = 0; i < Count; i++)
        {
            Transform orb = _orbs[i];
            if (orb == null) continue;

            if (!_homing[i])
            {
                float t = Mathf.Clamp01(_time / ScatterTime);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                Vector3 previous = orb.position;
                orb.position = Vector3.Lerp(_origins[i], _scatterTargets[i], eased);
                Orient(orb, orb.position - previous, 1f);
                if (t >= 1f)
                {
                    _homing[i] = true;
                    _homingTime[i] = -HomingStagger * i;
                    _homingStartDistance[i] = 0f;
                }

                continue;
            }

            _homingTime[i] += dt;
            if (_homingTime[i] < 0f) continue;

            Vector3 toTarget = target - orb.position;
            float distance = toTarget.magnitude;
            if (_homingStartDistance[i] <= 0f) _homingStartDistance[i] = Mathf.Max(distance, 0.01f);

            float time = _homingTime[i];
            float speed = HomingStartSpeed + HomingAcceleration * time * time;
            Vector3 desired = distance > 0.0001f ? toTarget / distance * speed : Vector3.zero;
            _velocities[i] = Vector3.Lerp(_velocities[i], desired, 1f - Mathf.Exp(-HomingSteering * dt));

            float step = _velocities[i].magnitude * dt;
            if (distance <= ArriveDistance || step >= distance)
            {
                Destroy(orb.gameObject);
                _orbs[i] = null;
                _alive--;
                continue;
            }

            orb.position += _velocities[i] * dt;
            float shrink = Mathf.SmoothStep(0f, 1f, distance / _homingStartDistance[i]);
            Orient(orb, _velocities[i], shrink);
        }

        if (_alive <= 0)
        {
            Destroy(gameObject);
            return;
        }

        UpdateLight();
    }

    private void UpdateLight()
    {
        Vector3 sum = Vector3.zero;
        float strength = 0f;
        for (int i = 0; i < Count; i++)
        {
            if (_orbs[i] == null) continue;
            sum += _orbs[i].position;
            strength += _orbs[i].localScale.z / (OrbShape.z * _baseScale);
        }

        _light.transform.position = sum / _alive;
        _light.intensity = LightIntensity * strength / Count;
    }

    private void OnDestroy()
    {
        Destroy(_mesh);
        Destroy(_material);
    }
}
