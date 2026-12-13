using System;
using System.Collections.Generic;
using Enforcement.LayeredTerrain;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

internal sealed class ChunkCdtBuilder : IDisposable
{
    private const int RefinementPasses = 4;
    private const float PointTolerance = NavGeometry.Epsilon * 3f;
    private struct EdgeKey : IEquatable<EdgeKey>
    {
        public int2 a;
        public int2 b;
        public ushort layer;

        public EdgeKey(float2 a, float2 b, ushort layer)
        {
            this.a = (int2)math.round(a * 10000f);
            this.b = (int2)math.round(b * 10000f);
            if (this.a.x > this.b.x || (this.a.x == this.b.x && this.a.y > this.b.y))
                (this.a, this.b) = (this.b, this.a);
            this.layer = layer;
        }

        public bool Equals(EdgeKey other) => math.all(a == other.a) && math.all(b == other.b) &&
            layer == other.layer;

        public override int GetHashCode() => unchecked((int)(math.hash(new int4(a, b)) * 397u ^ layer));
    }

    public NativeList<NavTriangle> triangles = new(Allocator.Persistent);
    public NativeList<float2> vertices = new(Allocator.Persistent);
    public NativeArray<NavChunkMeta> chunks;
    public NativeArray<float> heights;
    public NavGridLookupCache lookup;

    private readonly TerrainNavSource _source;
    private readonly Dictionary<EdgeKey, int2> _openEdges = new();
    private readonly List<List<Vector2>> _obstacles = new();
    private readonly List<List<Vector2>> _layerPolygons = new();
    private Rect[] _polygonBounds;
    private readonly List<NavSegment> _segments = new();
    private readonly List<NavSegment> _portalSegments = new();
    private readonly List<int2> _constraints = new();
    private readonly List<int2> _splitConstraints = new();
    private NativeList<int3> _previousTriangulation = new(128, Allocator.Persistent);
    private readonly List<int> _segmentPoints = new();
    private NativeList<float2> _points = new(128, Allocator.Persistent);
    private NativeList<int3> _built = new(128, Allocator.Persistent);
    private readonly float _size;
    private readonly float2 _origin;
    private readonly int2 _dims;
    private readonly int _layerStride;
    private readonly float _maxLayerJumpHeight;
    private readonly float _maxTriangleArea;
    private readonly float _minimumAngleCos;
    private readonly float _edgeSpacing;

    public ChunkCdtBuilder(TerrainNavSource source, float size, float maxLayerJumpHeight = 0f,
        float maxTriangleArea = 0f, float minimumAngle = 0f)
    {
        _source = source;
        _maxLayerJumpHeight = math.max(0f, maxLayerJumpHeight);
        _maxTriangleArea = math.max(0f, maxTriangleArea);
        _minimumAngleCos = math.cos(math.radians(math.clamp(minimumAngle, 0f, 35f)));
        _edgeSpacing = math.sqrt(_maxTriangleArea * (4f / 1.7320508f));
        _size = math.max(1f, math.round(size));
        _origin = math.floor(source.min / _size) * _size;
        _dims = math.max(1, (int2)math.ceil((source.max - _origin) / _size));
        _layerStride = checked(_dims.x * _dims.y);
        chunks = new NativeArray<NavChunkMeta>(checked(_layerStride * source.layers.Count), Allocator.Persistent);
        heights = new NativeArray<float>(source.layers.Count, Allocator.Persistent);
        for (int i = 0; i < heights.Length; i++)
            heights[i] = source.layers[i].maxY;
        lookup = new NavGridLookupCache(_origin, _dims, _size, chunks.Length);
    }

    public void Build()
    {
        for (int layer = 0; layer < _source.layers.Count; layer++)
        {
            if (_source.layers[layer].polyCount == 0)
                continue;

            CollectPortalSegments(layer);
            int first = layer * _layerStride;
            for (int cell = 0; cell < _layerStride; cell++)
                BuildChunk(first + cell);
        }
        for (int i = 0; i < triangles.Length; i++)
            Stitch(i);
        if (_maxLayerJumpHeight > 0f)
            StitchLayerTransitions();
        _openEdges.Clear();
    }

    private void Stitch(int index)
    {
        for (int edge = 0; edge < 3; edge++)
        {
            var triangle = triangles[index];
            var key = new EdgeKey(vertices[triangle.vertices[edge]],
                vertices[triangle.vertices[(edge + 1) % 3]], triangle.layerId);
            if (!_openEdges.TryGetValue(key, out var other))
            {
                _openEdges.Add(key, new int2(index, edge));
                continue;
            }

            Link(new int2(index, edge), other);
            _openEdges.Remove(key);
        }
    }

    private void StitchLayerTransitions()
    {
        var boundaries = new Dictionary<EdgeKey, List<int2>>();
        foreach (var entry in _openEdges)
        {
            var edge = entry.Value;
            var triangle = triangles[edge.x];
            var key = new EdgeKey(vertices[triangle.vertices[edge.y]],
                vertices[triangle.vertices[(edge.y + 1) % 3]], 0);
            if (!boundaries.TryGetValue(key, out var matches))
                boundaries.Add(key, matches = new List<int2>());
            matches.Add(edge);
        }

        foreach (var matches in boundaries.Values)
        {
            for (int i = 0; i < matches.Count; i++)
            {
                int2 edge = matches[i];
                var triangle = triangles[edge.x];
                if (triangle.neighbors[edge.y] >= 0)
                    continue;

                float2 start = vertices[triangle.vertices[edge.y]];
                int best = -1;
                float nearest = _maxLayerJumpHeight;
                for (int j = i + 1; j < matches.Count; j++)
                {
                    int2 candidate = matches[j];
                    var other = triangles[candidate.x];
                    if (triangle.layerId == other.layerId || other.neighbors[candidate.y] >= 0 ||
                        !math.all(start == vertices[other.vertices[(candidate.y + 1) % 3]]))
                        continue;

                    float difference = math.abs(heights[triangle.layerId] - heights[other.layerId]);
                    if (difference <= nearest && (best < 0 || difference < nearest))
                    {
                        best = j;
                        nearest = difference;
                    }
                }

                if (best >= 0)
                    Link(edge, matches[best]);
            }
        }
    }

    private void Link(int2 first, int2 second)
    {
        var triangle = triangles[first.x];
        var adjacent = triangles[second.x];
        triangle.neighbors[first.y] = second.x;
        adjacent.neighbors[second.y] = first.x;
        triangles[first.x] = triangle;
        triangles[second.x] = adjacent;
    }

    private void CollectPortalSegments(int layer)
    {
        _portalSegments.Clear();
        if (_maxLayerJumpHeight <= 0f)
            return;

        for (int other = 0; other < _source.layers.Count; other++)
        {
            var source = _source.layers[other];
            if (other == layer || source.polyCount == 0)
                continue;

            bool include = math.abs(heights[other] - heights[layer]) <= _maxLayerJumpHeight;
            for (int neighbor = 0; neighbor < _source.layers.Count && !include; neighbor++)
                if (_source.layers[neighbor].polyCount > 0 &&
                    math.abs(heights[neighbor] - heights[layer]) <= _maxLayerJumpHeight)
                    include = _source.BlocksLayer(other, neighbor);
            if (!include)
                continue;

            for (int n = 0; n < source.polyCount; n++)
            {
                var polygon = _source.polygons[source.polyStartIndex + n];
                for (int edge = 0; edge < polygon.Count; edge++)
                    _portalSegments.Add(ToSegment(polygon[edge], polygon[(edge + 1) % polygon.Count]));
            }
        }
    }

    private void CollectChunkPolygons(TerrainLayerData layer, float2 min, List<List<Vector2>> output)
    {
        if (_polygonBounds == null)
        {
            _polygonBounds = new Rect[_source.polygons.Count];
            for (int i = 0; i < _polygonBounds.Length; i++)
                _polygonBounds[i] = PolygonUtility.Bounds(_source.polygons[i]);
        }

        var chunk = new Rect(min.x - 0.01f, min.y - 0.01f, _size + 0.02f, _size + 0.02f);
        for (int n = 0; n < layer.polyCount; n++)
        {
            int index = layer.polyStartIndex + n;
            if (_polygonBounds[index].Overlaps(chunk))
                output.Add(_source.polygons[index]);
        }
    }

    private void BuildChunk(int id)
    {
        int cell = id % _layerStride;
        int layer = id / _layerStride;
        float2 min = _origin + new float2(cell % _dims.x, cell / _dims.x) * _size;
        var sourceLayer = _source.layers[layer];
        _built.Clear();
        if (sourceLayer.polyCount > 0)
        {
            var polygon = _layerPolygons;
            _layerPolygons.Clear();
            CollectChunkPolygons(sourceLayer, min, _layerPolygons);
            _obstacles.Clear();
            for (int i = 0; i < _source.layers.Count; i++)
                if (_source.BlocksLayer(i, layer))
                    CollectChunkPolygons(_source.layers[i], min, _obstacles);
            _segments.Clear();
            foreach (var layerPolygon in _layerPolygons)
                AddPolygon(layerPolygon, min);
            foreach (var obstacle in _obstacles)
                AddPolygon(obstacle, min);

            AddBorder(min);
            BuildConstraints();
            if (_maxTriangleArea > 0f)
                SplitConstraintEdges();

            using var constraints = new NativeArray<int2>(_constraints.ToArray(), Allocator.TempJob);
            using var failed = new NativeReference<int>(Allocator.TempJob);
            int boundaryPoints = _points.Length;
            if (_maxTriangleArea > 0f)
                SeedInterior(min, polygon);

            bool success = Triangulate(min, constraints, failed);
            if (!success && _points.Length > boundaryPoints)
            {
                _points.ResizeUninitialized(boundaryPoints);
                success = Triangulate(min, constraints, failed);
            }

            if (!success)
            {
                Debug.LogError($"Navigation triangulation could not recover a constraint in chunk {id}.");
                _built.Clear();
            }
            else if (_maxTriangleArea > 0f)
                Refine(min, polygon, constraints, failed);

            for (int i = _built.Length - 1; i >= 0; i--)
            {
                int3 triangle = _built[i];
                float2 center = (_points[triangle.x] + _points[triangle.y] + _points[triangle.z]) / 3f;
                if (!IsWalkable(center, polygon))
                    _built.RemoveAtSwapBack(i);
            }
        }

        var chunk = new NavChunkMeta { triSlotStart = triangles.Length, triCount = _built.Length };
        chunks[id] = chunk;
        for (int i = 0; i < chunk.triCount; i++)
        {
            int3 local = _built[i];
            int3 destination = new int3(0, 1, 2) + vertices.Length;
            for (int v = 0; v < 3; v++)
                vertices.Add(_points[local[v]]);
            triangles.Add(new NavTriangle
            {
                vertices = destination,
                neighbors = new int3(-1),
                layerId = (ushort)layer,
                centroid = (vertices[destination.x] + vertices[destination.y] + vertices[destination.z]) / 3f
            });
        }
        lookup.Build(id, min, chunk, triangles.AsArray(), vertices.AsArray());
    }

    private bool Triangulate(float2 min, NativeArray<int2> constraints, NativeReference<int> failed)
    {
        failed.Value = 0;
        _built.Clear();
        new TriangulateNavChunkJob
        {
            points = _points, constraints = constraints, triangles = _built, failed = failed, min = min, size = _size
        }.Schedule().Complete();
        return failed.Value == 0;
    }

    private void SplitConstraintEdges()
    {
        _splitConstraints.Clear();
        foreach (int2 edge in _constraints)
        {
            int first = edge.x;
            int last = edge.y;
            float2 a = _points[first];
            float2 b = _points[last];
            if (a.x > b.x || (a.x == b.x && a.y > b.y))
            {
                (a, b) = (b, a);
                (first, last) = (last, first);
            }

            int pieces = math.max(1, (int)math.ceil(math.distance(a, b) / _edgeSpacing));
            int previous = first;
            for (int i = 1; i < pieces; i++)
            {
                int next = AddPoint((float2)math.lerp((double2)a, (double2)b, (double)i / pieces));
                if (next != previous)
                    _splitConstraints.Add(new int2(previous, next));
                previous = next;
            }
            if (previous != last)
                _splitConstraints.Add(new int2(previous, last));
        }
        _constraints.Clear();
        _constraints.AddRange(_splitConstraints);
    }

    private void SeedInterior(float2 min, List<List<Vector2>> polygon)
    {
        float step = _edgeSpacing * 0.92f;
        float rowStep = step * 0.8660254f;
        int rows = (int)math.ceil(_size / rowStep);
        int columns = (int)math.ceil(_size / step);
        for (int row = 0; row < rows; row++)
        for (int column = 0; column < columns; column++)
        {
            float2 point = min + new float2((column + 0.25f + (row & 1) * 0.5f) * step,
                (row + 0.5f) * rowStep);
            TryAddInterior(point, min, polygon, step * 0.42f);
        }
    }

    private void Refine(float2 min, List<List<Vector2>> polygon, NativeArray<int2> constraints,
        NativeReference<int> failed)
    {
        for (int pass = 0; pass < RefinementPasses; pass++)
        {
            int before = _points.Length;
            for (int i = 0; i < _built.Length; i++)
            {
                int3 triangle = _built[i];
                float2 a = _points[triangle.x];
                float2 b = _points[triangle.y];
                float2 c = _points[triangle.z];
                float2 center = (a + b + c) / 3f;
                if (!IsWalkable(center, polygon))
                    continue;

                float area = (float)NavGeometry.Cross(a, b, c) * 0.5f;
                bool oversized = area > _maxTriangleArea;
                bool narrow = area >= _maxTriangleArea * 0.15f &&
                    NavGeometry.MinimumAngleCos(a, b, c) > _minimumAngleCos;
                if (!oversized && !narrow)
                    continue;

                if (NavGeometry.TryCircumcenter(a, b, c, out float2 circumcenter) &&
                    TryAddInterior(circumcenter, min, polygon, _edgeSpacing * 0.22f))
                    continue;

                float2 midpoint = NavGeometry.LongestEdgeMidpoint(a, b, c);
                if (TryAddInterior(midpoint, min, polygon, _edgeSpacing * 0.20f))
                    continue;
                if (oversized)
                    TryAddInterior(center, min, polygon, PointTolerance);
            }

            if (_points.Length == before)
                return;
            _previousTriangulation.Clear();
            _previousTriangulation.AddRange(_built.AsArray());
            if (Triangulate(min, constraints, failed))
                continue;

            _points.ResizeUninitialized(before);
            _built.Clear();
            _built.AddRange(_previousTriangulation.AsArray());
            return;
        }
    }

    private bool TryAddInterior(float2 point, float2 min, List<List<Vector2>> polygon, float clearance)
    {
        point = NavGeometry.Snap(point);
        if (!math.all(math.isfinite(point)) || math.any(point <= min + PointTolerance) ||
            math.any(point >= min + _size - PointTolerance) || !IsWalkable(point, polygon))
            return false;

        float distanceSq = clearance * clearance;
        foreach (var segment in _segments)
            if (math.distancesq(point, NavGeometry.Project(point, segment.a, segment.b)) < distanceSq)
                return false;
        for (int i = 0; i < _points.Length; i++)
            if (math.distancesq(point, _points[i]) < distanceSq)
                return false;

        _points.Add(point);
        return true;
    }

    private bool IsWalkable(float2 point, List<List<Vector2>> polygons)
    {
        var sample = new Vector2(point.x, point.y);
        bool inside = false;
        foreach (var polygon in polygons)
            if (PolygonUtility.Contains(polygon, sample))
            {
                inside = true;
                break;
            }
        if (!inside)
            return false;
        foreach (var obstacle in _obstacles)
            if (PolygonUtility.Contains(obstacle, sample))
                return false;
        return true;
    }

    private void AddBorder(float2 min)
    {
        float2 right = min + new float2(_size, 0f);
        float2 top = min + new float2(0f, _size);
        float2 max = min + _size;
        _segments.Add(new NavSegment { a = min, b = right });
        _segments.Add(new NavSegment { a = right, b = max });
        _segments.Add(new NavSegment { a = max, b = top });
        _segments.Add(new NavSegment { a = top, b = min });
    }

    private static NavSegment ToSegment(Vector2 a, Vector2 b) =>
        new() { a = new float2(a.x, a.y), b = new float2(b.x, b.y) };

    private void AddPolygon(List<Vector2> polygon, float2 min)
    {
        int count = polygon.Count == 2 ? 1 : polygon.Count;
        for (int i = 0; i < count; i++)
            AddClipped(ToSegment(polygon[i], polygon[(i + 1) % polygon.Count]), min);
    }

    private void AddClipped(NavSegment segment, float2 min)
    {
        float2 delta = segment.b - segment.a;
        double enter = 0d;
        double exit = 1d;
        for (int axis = 0; axis < 2; axis++)
        {
            if (math.abs(delta[axis]) < 1e-7f)
            {
                if (segment.a[axis] < min[axis] || segment.a[axis] > min[axis] + _size)
                    return;
                continue;
            }

            double t0 = ((double)min[axis] - segment.a[axis]) / delta[axis];
            double t1 = ((double)min[axis] + _size - segment.a[axis]) / delta[axis];
            enter = math.max(enter, math.min(t0, t1));
            exit = math.min(exit, math.max(t0, t1));
        }
        if (enter > exit)
            return;
        float2 a = NavGeometry.Snap((float2)((double2)segment.a + (double2)delta * enter));
        float2 b = NavGeometry.Snap((float2)((double2)segment.a + (double2)delta * exit));
        _segments.Add(new NavSegment { a = a, b = b });
    }

    private void BuildConstraints()
    {
        _points.Clear();
        _constraints.Clear();
        foreach (var segment in _segments)
        {
            AddPoint(segment.a);
            AddPoint(segment.b);
        }

        for (int i = 0; i < _segments.Count; i++)
        {
            var segment = _segments[i];
            for (int j = i + 1; j < _segments.Count; j++)
                AddIntersection(segment, _segments[j]);

            foreach (var portal in _portalSegments)
            {
                if (NavGeometry.OnSegment(portal.a, segment))
                    AddPoint(portal.a);
                if (NavGeometry.OnSegment(portal.b, segment))
                    AddPoint(portal.b);
                AddIntersection(segment, portal);
            }
        }

        foreach (var segment in _segments)
        {
            _segmentPoints.Clear();
            float2 edge = segment.b - segment.a;
            for (int i = 0; i < _points.Length; i++)
            {
                if (!NavGeometry.OnSegment(_points[i], segment))
                    continue;
                float distance = math.dot(_points[i] - segment.a, edge);
                int index = _segmentPoints.Count;
                _segmentPoints.Add(i);
                while (index > 0 && math.dot(_points[_segmentPoints[index - 1]] - segment.a, edge) > distance)
                {
                    _segmentPoints[index] = _segmentPoints[index - 1];
                    index--;
                }
                _segmentPoints[index] = i;
            }

            for (int i = 1; i < _segmentPoints.Count; i++)
            {
                int a = _segmentPoints[i - 1];
                int b = _segmentPoints[i];
                var key = new int2(math.min(a, b), math.max(a, b));
                if (!_constraints.Contains(key))
                    _constraints.Add(key);
            }
        }
    }

    private void AddIntersection(NavSegment a, NavSegment b)
    {
        double2 r = (double2)a.b - a.a;
        double2 s = (double2)b.b - b.a;
        double2 delta = (double2)b.a - a.a;
        double divisor = Cross(r, s);
        if (math.abs(divisor) < 1e-9)
            return;
        double length = math.length(r);
        if (length > 0d && math.abs(Cross(r, delta)) / length <= NavGeometry.Epsilon &&
            math.abs(Cross(r, delta + s)) / length <= NavGeometry.Epsilon)
            return;
        double t = Cross(delta, s) / divisor;
        double u = Cross(delta, r) / divisor;
        if (t > 0d && t < 1d && u > 0d && u < 1d)
            AddPoint((float2)((double2)a.a + r * t));
    }

    private int AddPoint(float2 point)
    {
        point = NavGeometry.Snap(point);
        for (int i = 0; i < _points.Length; i++)
            if (math.all(_points[i] == point))
                return i;
        _points.Add(point);
        return _points.Length - 1;
    }

    private static double Cross(double2 a, double2 b) => a.x * b.y - a.y * b.x;

    public void Dispose()
    {
        lookup.Dispose();
        heights.Dispose();
        chunks.Dispose();
        vertices.Dispose();
        triangles.Dispose();
        _built.Dispose();
        _previousTriangulation.Dispose();
        _points.Dispose();
    }
}
