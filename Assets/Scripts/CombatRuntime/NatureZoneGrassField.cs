using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class NatureZoneGrassField : MonoBehaviour
{
    private const int MaxInstancesPerCall = 1023;
    private const float CellSize = 0.5f;
    private const float SpawnChance = 0.1f;
    private const float DrawRadius = 20f;
    private const float EvictRadius = 40f;
    private const float RebuildInterval = 0.15f;
    private const float EvictInterval = 2f;
    private const int RaycastBudget = 400;
    private const float RayHeight = 8f;
    private const float RayLength = 24f;
    private const float MinGroundNormalY = 0.5f;
    private const float TuftWidthScale = 0.55f;
    private const float TuftHeightScale = 0.5f;
    private const int BladesPerTuft = 14;
    private const int BladeRings = 4;
    private const float TuftSpreadRadius = 0.45f;
    private const int ScatterPrimeA = 7919;
    private const int ScatterPrimeB = 7907;

    private struct Cell
    {
        public bool valid;
        public Matrix4x4 matrix;
    }

    private readonly Dictionary<long, Cell> _cells = new Dictionary<long, Cell>();
    private readonly List<long> _evict = new List<long>();
    private readonly List<Matrix4x4> _visible = new List<Matrix4x4>();
    private readonly Matrix4x4[] _batch = new Matrix4x4[MaxInstancesPerCall];
    private Material _material;
    private Mesh _mesh;
    private float _nextRebuild;
    private float _nextEvict;

    private void Awake()
    {
        Shader shader = Shader.Find("Enforcement/NatureGrassTuft");
        if (shader != null)
        {
            _material = new Material(shader);
            _material.enableInstancing = true;
            _material.hideFlags = HideFlags.HideAndDontSave;
        }
        _mesh = BuildTuftMesh();
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
        if (_mesh != null) Destroy(_mesh);
    }

    private void LateUpdate()
    {
        if (_material == null) return;

        if (NatureZone.ActiveZones.Count == 0)
        {
            if (_cells.Count > 0 || _visible.Count > 0)
            {
                _cells.Clear();
                _visible.Clear();
            }
            return;
        }

        if (Time.time >= _nextRebuild)
        {
            _nextRebuild = Time.time + RebuildInterval;
            Rebuild();
        }
        Draw();
    }

    private bool TryGetFocus(out Vector3 focus)
    {
        PlayerManager player = PlayerManager.Instance;
        if (player != null)
        {
            focus = player.transform.position;
            return true;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            focus = cam.transform.position;
            return true;
        }

        for (int i = 0; i < NatureZone.ActiveZones.Count; i++)
        {
            NatureZone zone = NatureZone.ActiveZones[i];
            if (zone != null)
            {
                focus = zone.transform.position;
                return true;
            }
        }
        focus = Vector3.zero;
        return false;
    }

    private bool InAnyZone(float x, float z)
    {
        for (int i = 0; i < NatureZone.ActiveZones.Count; i++)
        {
            NatureZone zone = NatureZone.ActiveZones[i];
            if (zone != null && zone.ContainsTarget(x, z)) return true;
        }
        return false;
    }

    private float ReferenceHeight()
    {
        for (int i = 0; i < NatureZone.ActiveZones.Count; i++)
        {
            NatureZone zone = NatureZone.ActiveZones[i];
            if (zone != null) return zone.transform.position.y;
        }
        return 0f;
    }

    private void Rebuild()
    {
        if (!TryGetFocus(out Vector3 focus)) return;

        int range = Mathf.CeilToInt(DrawRadius / CellSize);
        int side = range * 2 + 1;
        int total = side * side;
        int prime = total % ScatterPrimeA == 0 ? ScatterPrimeB : ScatterPrimeA;
        int originX = Mathf.FloorToInt(focus.x / CellSize);
        int originZ = Mathf.FloorToInt(focus.z / CellSize);
        float referenceY = ReferenceHeight();
        float drawSqr = DrawRadius * DrawRadius;
        int budget = RaycastBudget;

        _visible.Clear();
        long offset = (long)(Random.value * total);
        for (int i = 0; i < total; i++)
        {
            int index = (int)((offset + (long)i * prime) % total);
            int cx = originX + index % side - range;
            int cz = originZ + index / side - range;

            float centerX = (cx + 0.5f) * CellSize;
            float centerZ = (cz + 0.5f) * CellSize;
            float fx = centerX - focus.x;
            float fz = centerZ - focus.z;
            if (fx * fx + fz * fz > drawSqr) continue;
            if (Hash01(cx, cz, 6) >= SpawnChance) continue;
            if (!InAnyZone(centerX, centerZ)) continue;

            long key = ((long)cx << 32) ^ (uint)cz;
            if (!_cells.TryGetValue(key, out Cell cell))
            {
                if (budget <= 0) continue;
                budget--;
                cell = Resolve(cx, cz, referenceY);
                _cells[key] = cell;
            }
            if (cell.valid) _visible.Add(cell.matrix);
        }

        if (Time.time >= _nextEvict)
        {
            _nextEvict = Time.time + EvictInterval;
            Evict(focus);
        }
    }

    private void Evict(Vector3 focus)
    {
        float evictSqr = EvictRadius * EvictRadius;
        _evict.Clear();
        foreach (KeyValuePair<long, Cell> pair in _cells)
        {
            int cx = (int)(pair.Key >> 32);
            int cz = (int)(pair.Key & 0xFFFFFFFFL);
            float dx = (cx + 0.5f) * CellSize - focus.x;
            float dz = (cz + 0.5f) * CellSize - focus.z;
            if (dx * dx + dz * dz > evictSqr) _evict.Add(pair.Key);
        }
        for (int i = 0; i < _evict.Count; i++) _cells.Remove(_evict[i]);
    }

    private static float Hash01(int x, int z, int salt)
    {
        uint h = (uint)x * 73856093u ^ (uint)z * 19349663u ^ (uint)salt * 83492791u;
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return (h & 0xFFFFFFu) / (float)0x1000000;
    }

    private static Cell Resolve(int cx, int cz, float referenceY)
    {
        Cell cell = new Cell();
        if (Hash01(cx, cz, 6) >= SpawnChance) return cell;
        float px = (cx + Hash01(cx, cz, 1)) * CellSize;
        float pz = (cz + Hash01(cx, cz, 2)) * CellSize;
        Vector3 origin = new Vector3(px, referenceY + RayHeight, pz);

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, RayLength, ~0, QueryTriggerInteraction.Ignore)) return cell;
        if (hit.normal.y < MinGroundNormalY) return cell;
        if (hit.collider.GetComponentInParent<EnemyBase>() != null) return cell;
        if (hit.collider.GetComponentInParent<PlayerManager>() != null) return cell;

        float scale = 0.65f + Hash01(cx, cz, 3) * 0.7f;
        float heightVariation = 0.8f + Hash01(cx, cz, 5) * 0.4f;
        Vector3 size = new Vector3(TuftWidthScale * scale, TuftHeightScale * scale * heightVariation, TuftWidthScale * scale);
        Quaternion yaw = Quaternion.Euler(0f, Hash01(cx, cz, 4) * 360f, 0f);
        cell.matrix = Matrix4x4.TRS(hit.point, yaw, size);
        cell.valid = true;
        return cell;
    }

    private void Draw()
    {
        int total = _visible.Count;
        for (int start = 0; start < total; start += MaxInstancesPerCall)
        {
            int count = Mathf.Min(MaxInstancesPerCall, total - start);
            _visible.CopyTo(start, _batch, 0, count);
            Graphics.DrawMeshInstanced(_mesh, 0, _material, _batch, count, null, ShadowCastingMode.Off, false);
        }
    }

    private static Mesh BuildTuftMesh()
    {
        System.Random random = new System.Random(1234);
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        for (int b = 0; b < BladesPerTuft; b++)
        {
            float spread = TuftSpreadRadius * Mathf.Sqrt((float)random.NextDouble());
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector3 basePosition = new Vector3(Mathf.Cos(angle) * spread, 0f, Mathf.Sin(angle) * spread);
            float height = (0.55f + 0.45f * (float)random.NextDouble()) * (1f - 0.3f * spread / TuftSpreadRadius);
            float width = 0.06f + 0.04f * (float)random.NextDouble();
            float leanAngle = angle + ((float)random.NextDouble() - 0.5f) * 1.6f;
            if (random.NextDouble() < 0.25) leanAngle = (float)random.NextDouble() * Mathf.PI * 2f;
            float bend = 0.15f + 0.45f * (float)random.NextDouble();
            float seed = (float)random.NextDouble();

            Vector3 direction = new Vector3(Mathf.Cos(leanAngle), 0f, Mathf.Sin(leanAngle));
            Vector3 side = new Vector3(-Mathf.Sin(leanAngle), 0f, Mathf.Cos(leanAngle));
            int start = vertices.Count;

            for (int r = 0; r <= BladeRings; r++)
            {
                float t = r / (float)BladeRings;
                Vector3 center = basePosition + direction * (bend * height * t * t) + Vector3.up * (height * t);
                Vector3 tangent = direction * (2f * bend * height * t) + Vector3.up * height;
                Vector3 normal = Vector3.Cross(tangent, side).normalized;
                float halfWidth = width * 0.5f * (1f - Mathf.Pow(t, 1.5f) * 0.92f);

                if (r == BladeRings)
                {
                    vertices.Add(center);
                    normals.Add(normal);
                    uvs.Add(new Vector2(seed, 1f));
                }
                else
                {
                    vertices.Add(center - side * halfWidth);
                    vertices.Add(center + side * halfWidth);
                    normals.Add(normal);
                    normals.Add(normal);
                    uvs.Add(new Vector2(seed, t));
                    uvs.Add(new Vector2(seed, t));
                }
            }

            for (int r = 0; r < BladeRings - 1; r++)
            {
                int i = start + r * 2;
                triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
                triangles.Add(i + 1); triangles.Add(i + 2); triangles.Add(i + 3);
            }
            int last = start + (BladeRings - 1) * 2;
            int tip = start + BladeRings * 2;
            triangles.Add(last); triangles.Add(tip); triangles.Add(last + 1);
        }

        Mesh mesh = new Mesh();
        mesh.name = "NatureGrassTuft";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1000f, 1000f, 1000f));
        return mesh;
    }
}
