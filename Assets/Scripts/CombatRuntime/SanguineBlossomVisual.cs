using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
internal sealed class SanguineBlossomVisual : MonoBehaviour
{
    private const int PetalCount = 5;
    private const float BloomEnd = 2.2f;

    private static readonly Color StemGreen = new Color(0.065f, 0.22f, 0.035f, 0.12f);
    private static readonly Color LeafGreen = new Color(0.11f, 0.32f, 0.055f, 0.26f);
    private static readonly Color PetalThroat = new Color(0.66f, 0.51f, 0.36f, 0.05f);
    private static readonly Color PetalIvory = new Color(0.89f, 0.86f, 0.79f, 0.04f);
    private static readonly Color BerryShade = new Color(0.23f, 0.006f, 0.022f, 0.38f);
    private static readonly Color BerryRed = new Color(0.87f, 0.022f, 0.065f, 0.52f);

    private readonly struct Part
    {
        public readonly int First;
        public readonly int Count;

        public Part(int first, int count)
        {
            First = first;
            Count = count;
        }
    }

    private readonly List<Vector3> _shape = new List<Vector3>();
    private readonly List<Color> _colors = new List<Color>();
    private readonly Part[] _leaves = new Part[3];
    private readonly Part[] _petals = new Part[PetalCount];
    private readonly Part[] _sepals = new Part[3];
    private readonly float[] _leafYaw = new float[3];
    private readonly float[] _petalYaw = new float[PetalCount];
    private readonly float[] _petalPitch = new float[PetalCount];
    private readonly float[] _petalDelay = new float[PetalCount];

    private Mesh _mesh;
    private Mesh _berryMesh;
    private Transform _berryTransform;
    private Material _material;
    private Vector3[] _vertices;
    private Part _seed;
    private Part _stem;
    private Part _berry;
    private Vector3 _tip;
    private Quaternion _headRotation;
    private float _age;
    private float _growthSpeed;

    public bool IsBloomed { get; private set; }

    private void Awake()
    {
        Shader shader = Resources.Load<Shader>("SanguineBlossom");
        if (shader == null)
        {
            IsBloomed = true;
            return;
        }

        var random = new System.Random(Guid.NewGuid().GetHashCode());
        BuildFlower(random);
        _material = new Material(shader);
        CreateBerry();
        _vertices = new Vector3[_shape.Count];
        _mesh = new Mesh { name = "Sanguine Blossom Mesh" };
        _mesh.MarkDynamic();
        Animate(0f);
        _mesh.SetTriangles(Sequence(_vertices.Length), 0);
        _mesh.SetColors(_colors);
        _mesh.RecalculateNormals();

        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.On;
    }

    private static int[] Sequence(int count)
    {
        var triangles = new int[count];
        for (int i = 0; i < count; i++)
            triangles[i] = i;
        return triangles;
    }

    private void CreateBerry()
    {
        var shape = _shape.GetRange(_berry.First, _berry.Count);
        var colors = _colors.GetRange(_berry.First, _berry.Count);
        _shape.RemoveRange(_berry.First, _berry.Count);
        _colors.RemoveRange(_berry.First, _berry.Count);

        _berryMesh = new Mesh { name = "Sanguine Berry Mesh" };
        _berryMesh.SetVertices(shape);
        _berryMesh.SetTriangles(Sequence(shape.Count), 0);
        _berryMesh.SetColors(colors);
        _berryMesh.RecalculateNormals();

        var berryObject = new GameObject("Berry");
        _berryTransform = berryObject.transform;
        _berryTransform.SetParent(transform, false);
        berryObject.AddComponent<MeshFilter>().sharedMesh = _berryMesh;
        MeshRenderer berryRenderer = berryObject.AddComponent<MeshRenderer>();
        berryRenderer.sharedMaterial = _material;
        berryRenderer.shadowCastingMode = ShadowCastingMode.On;
    }

    internal bool TryReleaseBerry(out Mesh mesh, out Material material, out Vector3 position, out float scale)
    {
        mesh = null;
        material = null;
        position = Vector3.zero;
        scale = 0f;
        if (_berryTransform == null || _berryMesh == null) return false;

        mesh = _berryMesh;
        material = new Material(_material);
        position = _berryTransform.position;
        scale = _berryTransform.lossyScale.x;
        _berryMesh = null;
        Destroy(_berryTransform.gameObject);
        _berryTransform = null;
        return true;
    }

    private void Update()
    {
        if (IsBloomed) return;

        _age = Mathf.Min(_age + Time.deltaTime * _growthSpeed, BloomEnd);
        Animate(_age);
        _mesh.RecalculateNormals();
        IsBloomed = _age >= BloomEnd;
    }

    private void BuildFlower(System.Random random)
    {
        _growthSpeed = Range(random, 0.94f, 1.12f) * 1.3f;
        float size = Range(random, 0.9f, 1.13f);
        float yaw = Range(random, 0f, 360f);
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        _tip = new Vector3(Range(random, -0.16f, 0.16f), Range(random, 0.78f, 1.06f), 0.10f) * size;
        _headRotation = Quaternion.Euler(Range(random, 14f, 29f), 0f, Range(random, -14f, 14f));

        _seed = AddRoundPart(new Vector3(0.09f, 0.055f, 0.13f) * size,
            new Color(0.12f, 0.034f, 0.026f), new Color(0.36f, 0.12f, 0.07f, 0.22f), 0f);
        _stem = AddSurface(6, 4, (angle, height) =>
        {
            float radius = Mathf.Lerp(0.031f, 0.017f, height) * size;
            return StemPoint(height) + new Vector3(Mathf.Cos(angle * 2f * Mathf.PI) * radius, 0f,
                Mathf.Sin(angle * 2f * Mathf.PI) * radius);
        }, (_, height) => Color.Lerp(StemGreen * 0.62f, StemGreen, height));

        for (int i = 0; i < _leaves.Length; i++)
        {
            _leafYaw[i] = i * 137.5f + Range(random, -20f, 20f);
            _leaves[i] = AddLeaf(Range(random, 0.24f, 0.37f) * size, Range(random, 0.062f, 0.092f) * size);
        }

        for (int i = 0; i < _sepals.Length; i++)
            _sepals[i] = AddLeaf(0.21f * size, 0.048f * size);

        for (int i = 0; i < PetalCount; i++)
        {
            _petalYaw[i] = i * (360f / PetalCount) + Range(random, -8f, 8f);
            _petalPitch[i] = Range(random, -9f, 9f);
            _petalDelay[i] = Range(random, 0f, 0.13f);
            float length = Range(random, 0.43f, 0.55f) * size;
            float width = Range(random, 0.23f, 0.28f) * size;
            float twist = Range(random, 0.06f, 0.16f);
            float ruffle = Range(random, 0f, 2f * Mathf.PI);
            Color ivory = Color.Lerp(PetalIvory, new Color(0.91f, 0.77f, 0.74f, 0.04f),
                Range(random, 0f, 0.4f));
            _petals[i] = AddSurface(4, 4, (u, t) =>
            {
                float edge = 2f * u - 1f;
                float fan = Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.87f), 1.55f);
                fan *= Mathf.Lerp(1f, 0.43f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, t)));
                float wave = Mathf.Sin(edge * 3f + ruffle);
                float lip = Mathf.Pow(t, 5f);
                float x = edge * (0.013f + width * fan) + twist * t * t;
                float y = 0.13f * Mathf.Sin(t * Mathf.PI * 0.85f) - 0.095f * Mathf.Abs(edge) * fan
                    + lip * (0.015f * wave - 0.075f);
                float z = 0.025f + length * t + lip * (0.017f * wave - 0.12f * Mathf.Abs(edge));
                return new Vector3(x, y, z);
            }, (u, t) =>
            {
                float shade = 1f - 0.14f * Mathf.Abs(2f * u - 1f);
                Color color = Color.Lerp(PetalThroat, ivory, Mathf.SmoothStep(0f, 1f, t * 2.65f));
                return new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
            });
        }

        _berry = AddRoundPart(new Vector3(0.124f, 0.112f, 0.123f) * size, BerryShade, BerryRed, 0.055f);
    }

    private Vector3 StemPoint(float height)
    {
        return new Vector3(_tip.x * height * height, _tip.y * height, _tip.z * height * height);
    }

    private Part AddLeaf(float length, float width)
    {
        return AddSurface(2, 4, (u, t) =>
        {
            float edge = 2f * u - 1f;
            float blade = Mathf.Pow(Mathf.Max(0.004f, Mathf.Sin(Mathf.PI * t)), 1.25f);
            return new Vector3(edge * width * blade, length * (0.45f * t
                + blade * (0.08f - 0.16f * edge * edge)), length * t);
        }, (u, t) =>
        {
            float vein = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(u - 0.5f) * 8f);
            Color green = Color.Lerp(StemGreen, LeafGreen, Mathf.Sin(t * Mathf.PI * 0.75f));
            return Color.Lerp(green, new Color(0.23f, 0.41f, 0.08f, 0.26f), vein * 0.5f);
        });
    }

    private Part AddRoundPart(Vector3 radius, Color baseColor, Color topColor, float lobes)
    {
        return AddSurface(8, 5, (u, v) =>
        {
            float yaw = u * 2f * Mathf.PI;
            float pitch = (v - 0.5f) * Mathf.PI * 0.998f;
            float ring = Mathf.Cos(pitch) * (1f + lobes * Mathf.Cos(yaw * 3f));
            return Vector3.Scale(radius,
                new Vector3(Mathf.Cos(yaw) * ring, Mathf.Sin(pitch), Mathf.Sin(yaw) * ring));
        }, (u, v) => Color.Lerp(baseColor, topColor, Mathf.SmoothStep(0f, 1f, v)));
    }

    private Part AddSurface(int columns, int rows, Func<float, float, Vector3> point, Func<float, float, Color> color)
    {
        int first = _shape.Count;
        int stride = columns + 1;
        var positions = new Vector3[(rows + 1) * stride];
        var colors = new Color[positions.Length];
        for (int row = 0; row <= rows; row++)
        {
            float v = (float)row / rows;
            for (int column = 0; column <= columns; column++)
            {
                float u = (float)column / columns;
                int index = row * stride + column;
                positions[index] = point(u, v);
                colors[index] = color(u, v);
            }
        }

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int a = row * stride + column;
                AddFace(a, a + stride, a + 1);
                AddFace(a + 1, a + stride, a + stride + 1);
            }
        }

        return new Part(first, _shape.Count - first);

        void AddFace(int a, int b, int c)
        {
            Color faceColor = (colors[a] + colors[b] + colors[c]) / 3f;
            _shape.Add(positions[a]);
            _shape.Add(positions[b]);
            _shape.Add(positions[c]);
            _colors.Add(faceColor);
            _colors.Add(faceColor);
            _colors.Add(faceColor);
        }
    }

    private void Animate(float time)
    {
        float seed = Stage(time, 0f, 0.28f) * (1f - Stage(time, 0.41f, 0.82f));
        float stalk = Stage(time, 0.34f, 1.16f);
        SetPart(_seed, Vector3.up * (0.016f + 0.11f * seed), Quaternion.Euler(0f, 0f, 26f),
            Vector3.one * VisibleScale(seed));
        SetPart(_stem, Vector3.zero, Quaternion.identity, Vector3.one * VisibleScale(stalk));

        for (int i = 0; i < _leaves.Length; i++)
        {
            float leaf = Stage(time, 0.55f + i * 0.09f, 1.27f + i * 0.08f);
            SetPart(_leaves[i], StemPoint(0.26f + i * 0.21f) * stalk,
                Quaternion.Euler(Mathf.Lerp(-66f, -7f, leaf), _leafYaw[i], 0f),
                Vector3.one * VisibleScale(leaf));
        }

        Vector3 head = _tip * stalk;
        float bud = Stage(time, 0.78f, 1.32f);
        float bloom = Stage(time, 1.18f, 1.98f);
        for (int i = 0; i < _sepals.Length; i++)
        {
            Quaternion rotation = _headRotation * Quaternion.Euler(0f, i * 120f + 34f, 0f)
                * Quaternion.Euler(Mathf.Lerp(-56f, 27f, bloom), 0f, 0f);
            SetPart(_sepals[i], head, rotation, Vector3.one * VisibleScale(bud));
        }

        for (int i = 0; i < PetalCount; i++)
        {
            float open = Stage(time, 1.16f + _petalDelay[i], 1.97f + _petalDelay[i]);
            float pitch = Mathf.Lerp(-76f, _petalPitch[i], open);
            Quaternion rotation = _headRotation * Quaternion.Euler(0f, _petalYaw[i], 0f)
                * Quaternion.Euler(pitch, 0f, 0f);
            float length = VisibleScale(bud * Mathf.Lerp(0.49f, 1f, open));
            SetPart(_petals[i], head, rotation, new Vector3(length * Mathf.Lerp(0.42f, 1f, open), length, length));
        }

        float berry = Stage(time, 1.53f, BloomEnd);
        Vector3 center = head + _headRotation * (Vector3.up * Mathf.Lerp(0.025f, 0.115f, berry));
        if (_berryTransform != null)
        {
            _berryTransform.localPosition = center;
            _berryTransform.localRotation = _headRotation;
            _berryTransform.localScale = Vector3.one * VisibleScale(berry);
        }

        _mesh.SetVertices(_vertices);
        _mesh.RecalculateBounds();
    }

    private void SetPart(Part part, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        Matrix4x4 matrix = Matrix4x4.TRS(position, rotation, scale);
        int end = part.First + part.Count;
        for (int i = part.First; i < end; i++)
            _vertices[i] = matrix.MultiplyPoint3x4(_shape[i]);
    }

    private static float Stage(float time, float start, float end)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));
    }

    private static float VisibleScale(float scale) => Mathf.Max(0.001f, scale);

    private static float Range(System.Random random, float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }

    private void OnDestroy()
    {
        Destroy(_mesh);
        Destroy(_berryMesh);
        Destroy(_material);
    }
}
