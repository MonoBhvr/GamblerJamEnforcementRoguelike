using UnityEngine;

public static class DroneEffects
{
    private static ParticleSystem _sparks;
    private static ParticleSystem _flashes;
    private static Texture2D _texture;
    private static Material _material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _sparks = null;
        _flashes = null;
        _texture = null;
        _material = null;
    }

    public static Shader GlowShader()
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        return shader;
    }

    public static Material CreateGlowMaterial(Texture texture)
    {
        Material material = new Material(GlowShader());
        if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", Color.white);
        if (texture != null) material.mainTexture = texture;
        return material;
    }

    public static void Muzzle(Vector3 position, Vector3 direction, Color color)
    {
        if (!Ensure()) return;

        EmitFlash(position, 0.35f, 0.06f, color);
        for (int i = 0; i < 3; i++)
        {
            Vector3 spread = Quaternion.AngleAxis(Random.Range(-20f, 20f), Vector3.up) * direction;
            EmitSpark(position, spread * Random.Range(4f, 9f), Random.Range(0.1f, 0.2f), Random.Range(0.08f, 0.14f), color);
        }
    }

    public static void Impact(Vector3 position, Color color)
    {
        if (!Ensure()) return;

        EmitFlash(position, 0.5f, 0.1f, Color.Lerp(color, Color.white, 0.5f));
        for (int i = 0; i < 5; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(2.5f, 6f);
            EmitSpark(position, velocity, Random.Range(0.15f, 0.3f), Random.Range(0.08f, 0.14f), color);
        }
    }

    private static void EmitSpark(Vector3 position, Vector3 velocity, float lifetime, float size, Color color)
    {
        _sparks.Emit(new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startLifetime = lifetime,
            startSize = size,
            startColor = color
        }, 1);
    }

    private static void EmitFlash(Vector3 position, float size, float lifetime, Color color)
    {
        _flashes.Emit(new ParticleSystem.EmitParams
        {
            position = position,
            velocity = Vector3.zero,
            startLifetime = lifetime,
            startSize = size,
            startColor = color
        }, 1);
    }

    private static bool Ensure()
    {
        if (_sparks != null && _flashes != null) return true;

        if (_texture == null) _texture = CreateTexture();
        if (_material == null) _material = CreateGlowMaterial(_texture);

        GameObject root = new GameObject("DroneEffects");
        Object.DontDestroyOnLoad(root);
        _sparks = CreateSystem(root.transform, "Sparks", true);
        _flashes = CreateSystem(root.transform, "Flashes", false);
        return true;
    }

    private static ParticleSystem CreateSystem(Transform parent, string name, bool stretched)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 512;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = _material;
        particleRenderer.sortingOrder = 5;
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
        if (stretched)
        {
            particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            particleRenderer.velocityScale = 0.05f;
            particleRenderer.lengthScale = 1.5f;
        }

        system.Play();
        return system;
    }

    private static Texture2D CreateTexture()
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - distance) * 1.8f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return texture;
    }
}
