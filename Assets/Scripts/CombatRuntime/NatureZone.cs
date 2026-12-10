using System.Collections.Generic;
using UnityEngine;

public class NatureZone : MonoBehaviour
{
    public const int ProfileSamples = 128;

    private static readonly int[] OctaveLobes = { 3, 7, 15, 31 };
    private static readonly float[] OctaveAmplitude = { 0.16f, 0.11f, 0.07f, 0.04f };
    private static readonly float[] OctaveStart = { 0f, 1.5f, 3.5f, 6f };
    private static readonly float[] OctaveFull = { 0.01f, 4f, 8f, 14f };
    private const float RadiusSmoothTime = 0.35f;
    private const float ProfileRebuildThreshold = 0.002f;

    public static readonly List<NatureZone> ActiveZones = new List<NatureZone>();

    public float radius;
    public float displayRadius;
    public float damagePerSecond;
    public float endTime;
    public readonly float[] profile = new float[ProfileSamples];

    private NATURE _nature;
    private readonly HashSet<EnemyBase> _enemiesInside = new HashSet<EnemyBase>();
    private bool _playerInside;
    private float _nextDamageTickTime;
    private float _radiusVelocity;
    private float _profileRadius = -1f;
    private float _maxProfileFactor = 1f;
    private float[][] _octaveValues;

    public void Initialize(NATURE nature, float initialRadius, float dps, float duration)
    {
        _nature = nature;
        radius = initialRadius;
        displayRadius = 0f;
        damagePerSecond = dps;
        endTime = float.IsPositiveInfinity(duration) ? float.PositiveInfinity : Time.time + duration;
        _nextDamageTickTime = Time.time + 1f;
        BuildOctaves(Random.Range(0, int.MaxValue));
        RebuildProfile();
        if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
        NatureZoneRenderer.Ensure();
    }

    private void OnDestroy()
    {
        ActiveZones.Remove(this);
        if (_nature != null)
        {
            if (_playerInside && !IsPlayerInAnyZone()) _nature.ExitNatureArea();
            foreach (EnemyBase enemy in _enemiesInside)
            {
                if (enemy != null && CombatHelper.GetContainingNatureZone(enemy.transform.position) == null)
                    _nature.ExitNatureArea(enemy);
            }
        }
        _enemiesInside.Clear();
    }

    private void Update()
    {
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        UpdateDisplayRadius();
        UpdatePlayerPresence();
        UpdateEnemyPresence();
    }

    public void Expand(float amount)
    {
        radius = Mathf.Max(0f, radius + amount);
        if (_nature != null)
        {
            radius = Mathf.Min(radius, _nature.GetMaxAreaRadius());
        }
    }

    public bool Contains(Vector3 worldPos)
    {
        Vector3 delta = worldPos - transform.position;
        float sqr = delta.x * delta.x + delta.z * delta.z;
        if (displayRadius <= 0f) return false;
        float maxRadius = displayRadius * _maxProfileFactor;
        if (sqr > maxRadius * maxRadius) return false;
        if (sqr <= 0f) return true;

        float u = Mathf.Atan2(delta.z, delta.x) * (0.5f / Mathf.PI) + 0.5f;
        float edge = displayRadius * SampleProfile(u);
        return sqr <= edge * edge;
    }

    public bool ContainsTarget(float x, float z)
    {
        Vector3 position = transform.position;
        float dx = x - position.x;
        float dz = z - position.z;
        float sqr = dx * dx + dz * dz;
        float maxRadius = radius * _maxProfileFactor;
        if (sqr > maxRadius * maxRadius) return false;
        if (sqr <= 0f) return true;

        float u = Mathf.Atan2(dz, dx) * (0.5f / Mathf.PI) + 0.5f;
        float edge = radius * SampleProfile(u);
        return sqr <= edge * edge;
    }

    public float GetEdgeRadius(float angleRadians)
    {
        return displayRadius * SampleProfile(angleRadians * (0.5f / Mathf.PI) + 0.5f);
    }

    public List<EnemyBase> GetEnemiesInside()
    {
        List<EnemyBase> candidates = CombatHelper.FindEnemiesInRadius(transform.position, displayRadius * _maxProfileFactor);
        List<EnemyBase> inside = new List<EnemyBase>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            EnemyBase enemy = candidates[i];
            if (enemy != null && Contains(enemy.transform.position)) inside.Add(enemy);
        }
        return inside;
    }

    public Vector3 GetRandomPointInside()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float distance = Mathf.Sqrt(Random.value) * GetEdgeRadius(angle);
        return transform.position + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
    }

    private float SampleProfile(float u)
    {
        float t = u * ProfileSamples - 0.5f;
        int i0 = Mathf.FloorToInt(t);
        float frac = t - i0;
        int a = ((i0 % ProfileSamples) + ProfileSamples) % ProfileSamples;
        int b = (a + 1) % ProfileSamples;
        return Mathf.Lerp(profile[a], profile[b], frac);
    }

    private void UpdateDisplayRadius()
    {
        displayRadius = Mathf.SmoothDamp(displayRadius, radius, ref _radiusVelocity, RadiusSmoothTime);
        if (Mathf.Abs(radius - displayRadius) < 0.0005f) displayRadius = radius;
        if (Mathf.Abs(displayRadius - _profileRadius) > ProfileRebuildThreshold) RebuildProfile();
    }

    private void BuildOctaves(int seed)
    {
        System.Random random = new System.Random(seed);
        _octaveValues = new float[OctaveLobes.Length][];
        for (int o = 0; o < OctaveLobes.Length; o++)
        {
            float[] values = new float[OctaveLobes[o]];
            for (int i = 0; i < values.Length; i++) values[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            _octaveValues[o] = values;
        }
    }

    private float SampleOctave(int octave, float u)
    {
        float[] values = _octaveValues[octave];
        int lobes = values.Length;
        float x = u * lobes;
        int i0 = Mathf.FloorToInt(x);
        float t = x - i0;
        t = t * t * (3f - 2f * t);
        return Mathf.Lerp(values[i0 % lobes], values[(i0 + 1) % lobes], t);
    }

    private void RebuildProfile()
    {
        _profileRadius = displayRadius;
        int octaves = OctaveLobes.Length;
        float[] weights = new float[octaves];
        float maxFactor = 1f;
        for (int o = 0; o < octaves; o++)
        {
            float t = Mathf.Clamp01((displayRadius - OctaveStart[o]) / Mathf.Max(0.0001f, OctaveFull[o] - OctaveStart[o]));
            weights[o] = t * t * (3f - 2f * t);
            maxFactor += OctaveAmplitude[o] * weights[o];
        }
        _maxProfileFactor = maxFactor;

        for (int i = 0; i < ProfileSamples; i++)
        {
            float u = (i + 0.5f) / ProfileSamples;
            float sum = 0f;
            for (int o = 0; o < octaves; o++)
            {
                if (weights[o] > 0f) sum += OctaveAmplitude[o] * weights[o] * SampleOctave(o, u);
            }
            profile[i] = 1f + sum;
        }
    }

    private void UpdatePlayerPresence()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null || _nature == null) return;

        bool inside = Contains(player.transform.position);
        if (inside && !_playerInside)
        {
            _playerInside = true;
            _nature.EnterNatureArea();
        }
        else if (!inside && _playerInside)
        {
            _playerInside = false;
            if (!IsPlayerInAnyZone()) _nature.ExitNatureArea();
        }
    }

    private void UpdateEnemyPresence()
    {
        bool dealTick = damagePerSecond > 0f && Time.time >= _nextDamageTickTime;
        if (dealTick) _nextDamageTickTime = Time.time + 1f;

        List<EnemyBase> allEnemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            EnemyBase enemy = allEnemies[i];
            if (enemy == null || enemy.isDead) continue;

            bool inside = Contains(enemy.transform.position);
            if (inside)
            {
                if (_enemiesInside.Add(enemy) && _nature != null) _nature.EnterNatureArea(enemy);
                if (dealTick && CombatHelper.GetContainingNatureZone(enemy.transform.position) == this)
                {
                    enemy.TakeDamage(new DamageContext
                    {
                        target = enemy,
                        baseDamage = damagePerSecond,
                        source = DamageSource.NatureZone
                    });
                }
            }
            else if (_enemiesInside.Remove(enemy) && _nature != null && CombatHelper.GetContainingNatureZone(enemy.transform.position) == null)
            {
                _nature.ExitNatureArea(enemy);
            }
        }
    }


    private static bool IsPlayerInAnyZone()
    {
        PlayerManager player = PlayerManager.Instance;
        if (player == null) return false;

        for (int i = 0; i < ActiveZones.Count; i++)
        {
            NatureZone zone = ActiveZones[i];
            if (zone != null && zone.Contains(player.transform.position)) return true;
        }
        return false;
    }
}
