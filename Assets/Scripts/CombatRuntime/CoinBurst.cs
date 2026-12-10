using UnityEngine;

internal sealed class CoinBurst : MonoBehaviour
{
    private const int MaxCoins = 60;
    private const float CoinSize = 0.4f;
    private const float ScatterTime = 0.5f;
    private const float PopTime = 0.15f;
    private const float HomingStagger = 0.07f;
    private const float MaxStaggerTotal = 0.7f;
    private const float HomingStartSpeed = 1.5f;
    private const float HomingAcceleration = 150f;
    private const float HomingSteering = 12f;
    private const float TargetHeight = 1f;
    private const float ArriveDistance = 0.15f;
    private const float ShrinkDistance = 1.2f;
    private const float LightRange = 4.5f;
    private const float LightIntensity = 2.5f;
    private static readonly Color LightColor = new Color(1f, 0.78f, 0.2f);

    private static GameObject _prefab;
    private static bool _prefabLoaded;

    private Light _light;
    private Transform[] _coins;
    private Vector3[] _origins;
    private Vector3[] _scatterTargets;
    private Vector3[] _velocities;
    private Vector3[] _spinAxes;
    private float[] _spinSpeeds;
    private float[] _homingTime;
    private bool[] _homing;
    private float _stagger;
    private float _baseScale;
    private float _time;
    private int _alive;

    internal static bool Spawn(int amount, Vector3 position)
    {
        if (amount <= 0) return false;

        if (!_prefabLoaded)
        {
            _prefab = Resources.Load<GameObject>("CoinFx");
            _prefabLoaded = true;
        }
        if (_prefab == null) return false;

        var go = new GameObject("CoinBurst");
        go.AddComponent<CoinBurst>().Initialize(Mathf.Min(amount, MaxCoins), position);
        return true;
    }

    private void Initialize(int count, Vector3 position)
    {
        _coins = new Transform[count];
        _origins = new Vector3[count];
        _scatterTargets = new Vector3[count];
        _velocities = new Vector3[count];
        _spinAxes = new Vector3[count];
        _spinSpeeds = new float[count];
        _homingTime = new float[count];
        _homing = new bool[count];
        _alive = count;
        _stagger = Mathf.Min(HomingStagger, MaxStaggerTotal / count);

        var lightObject = new GameObject("CoinLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.position = position;
        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = LightColor;
        _light.range = LightRange;
        _light.intensity = LightIntensity;
        _light.shadows = LightShadows.None;

        float angleOffset = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            GameObject coin = Instantiate(_prefab, position, Random.rotation, transform);
            if (i == 0) _baseScale = MeasureScale(coin);
            coin.transform.localScale = Vector3.one * (_baseScale * 0.01f);

            float angle = (angleOffset + i * (360f / count) + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
            float radius = Random.Range(1.0f, 2.2f);
            _coins[i] = coin.transform;
            _origins[i] = position;
            _scatterTargets[i] = position + new Vector3(Mathf.Cos(angle) * radius,
                Random.Range(0.2f, 1.1f), Mathf.Sin(angle) * radius);
            _spinAxes[i] = Random.onUnitSphere;
            _spinSpeeds[i] = Random.Range(360f, 900f);
        }
    }

    private float MeasureScale(GameObject coin)
    {
        Renderer[] renderers = coin.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 1f;

        Quaternion rotation = coin.transform.rotation;
        coin.transform.rotation = Quaternion.identity;
        coin.transform.localScale = Vector3.one;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        coin.transform.rotation = rotation;

        float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        return size > 0.0001f ? CoinSize / size : 1f;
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

        for (int i = 0; i < _coins.Length; i++)
        {
            Transform coin = _coins[i];
            if (coin == null) continue;

            coin.Rotate(_spinAxes[i], _spinSpeeds[i] * dt, Space.World);

            if (!_homing[i])
            {
                float t = Mathf.Clamp01(_time / ScatterTime);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                coin.position = Vector3.Lerp(_origins[i], _scatterTargets[i], eased);
                coin.localScale = Vector3.one * (_baseScale * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_time / PopTime)));
                if (t >= 1f)
                {
                    _homing[i] = true;
                    _homingTime[i] = -_stagger * i;
                }

                continue;
            }

            _homingTime[i] += dt;
            if (_homingTime[i] < 0f) continue;

            Vector3 toTarget = target - coin.position;
            float distance = toTarget.magnitude;
            float time = _homingTime[i];
            float speed = HomingStartSpeed + HomingAcceleration * time * time;
            Vector3 desired = distance > 0.0001f ? toTarget / distance * speed : Vector3.zero;
            _velocities[i] = Vector3.Lerp(_velocities[i], desired, 1f - Mathf.Exp(-HomingSteering * dt));

            float step = _velocities[i].magnitude * dt;
            if (distance <= ArriveDistance || step >= distance)
            {
                Destroy(coin.gameObject);
                _coins[i] = null;
                _alive--;
                continue;
            }

            coin.position += _velocities[i] * dt;
            coin.localScale = Vector3.one * (_baseScale * Mathf.SmoothStep(0.2f, 1f, distance / ShrinkDistance));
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
        for (int i = 0; i < _coins.Length; i++)
        {
            if (_coins[i] != null) sum += _coins[i].position;
        }

        _light.transform.position = sum / _alive;
        _light.intensity = LightIntensity * _alive / _coins.Length;
    }
}
