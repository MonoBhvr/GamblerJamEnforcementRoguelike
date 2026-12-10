using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

[BurstCompile]
internal struct TriangulateNavChunkJob : IJob
{
    public NativeList<float2> points;
    [ReadOnly] public NativeArray<int2> constraints;
    public NativeList<int3> triangles;
    public NativeReference<int> failed;
    public float2 min;
    public float size;

    public void Execute()
    {
        int count = points.Length;
        float2 center = min + size * 0.5f;
        points.Add(center + new float2(-4f, -2f) * size);
        points.Add(center + new float2(4f, -2f) * size);
        points.Add(center + new float2(0f, 4f) * size);
        triangles.Add(new int3(count, count + 1, count + 2));
        var boundary = new NativeList<int2>(Allocator.Temp);
        var fixedEdges = new NativeParallelHashSet<int2>(constraints.Length + 1, Allocator.Temp);

        for (int point = 0; point < count; point++)
        {
            boundary.Clear();
            for (int i = triangles.Length - 1; i >= 0; i--)
            {
                int3 tri = triangles[i];
                if (InCircle(tri, point) <= 0d)
                    continue;
                for (int e = 0; e < 3; e++)
                    ToggleEdge(ref boundary, new int2(tri[e], tri[(e + 1) % 3]));
                triangles.RemoveAtSwapBack(i);
            }
            for (int i = 0; i < boundary.Length; i++)
            {
                int2 edge = boundary[i];
                if (math.abs(NavGeometry.Cross(points[edge.x], points[edge.y], points[point])) > 1e-10)
                    triangles.Add(Orient(edge.x, edge.y, point));
            }
        }

        for (int i = triangles.Length - 1; i >= 0; i--)
            if (math.cmax(triangles[i]) >= count)
                triangles.RemoveAtSwapBack(i);

        for (int i = 0; i < constraints.Length; i++)
        {
            int2 edge = constraints[i];
            if (!Recover(edge, fixedEdges))
            {
                failed.Value = 1;
                break;
            }
            fixedEdges.Add(Key(edge));
        }

        if (failed.Value == 0)
            RestoreDelaunay(fixedEdges);

        points.ResizeUninitialized(count);
        fixedEdges.Dispose();
        boundary.Dispose();
    }

    private static int2 Key(int2 edge) => new(math.min(edge.x, edge.y), math.max(edge.x, edge.y));

    private static void ToggleEdge(ref NativeList<int2> boundary, int2 edge)
    {
        for (int i = 0; i < boundary.Length; i++)
        {
            if (!math.all(boundary[i] == edge.yx))
                continue;
            boundary.RemoveAtSwapBack(i);
            return;
        }
        boundary.Add(edge);
    }

    private int3 Orient(int a, int b, int c) =>
        NavGeometry.Cross(points[a], points[b], points[c]) > 0d ? new int3(a, b, c) : new int3(b, a, c);

    private double InCircle(int3 triangle, int point)
    {
        double2 p = points[point];
        double2 a = (double2)points[triangle.x] - p;
        double2 b = (double2)points[triangle.y] - p;
        double2 c = (double2)points[triangle.z] - p;
        return math.lengthsq(a) * (b.x * c.y - b.y * c.x) -
            math.lengthsq(b) * (a.x * c.y - a.y * c.x) + math.lengthsq(c) * (a.x * b.y - a.y * b.x);
    }

    private bool Intersects(int2 edge, int2 other)
    {
        if (math.any(edge == other.x) || math.any(edge == other.y))
            return false;
        float2 a = points[edge.x];
        float2 b = points[edge.y];
        float2 c = points[other.x];
        float2 d = points[other.y];
        return NavGeometry.Cross(a, b, c) * NavGeometry.Cross(a, b, d) < -1e-16 &&
            NavGeometry.Cross(c, d, a) * NavGeometry.Cross(c, d, b) < -1e-16;
    }

    private int FindOpposite(int2 edge, int start, out int opposite)
    {
        for (int i = start; i < triangles.Length; i++)
        {
            int3 tri = triangles[i];
            for (int e = 0; e < 3; e++)
            {
                if (tri[e] != edge.y || tri[(e + 1) % 3] != edge.x)
                    continue;
                opposite = tri[(e + 2) % 3];
                return i;
            }
        }
        opposite = -1;
        return -1;
    }

    private bool HasEdge(int2 target) => FindOpposite(target, 0, out _) >= 0 ||
        FindOpposite(target.yx, 0, out _) >= 0;

    private bool Recover(int2 target, NativeParallelHashSet<int2> fixedEdges)
    {
        int limit = triangles.Length * triangles.Length + 1;
        for (int pass = 0; pass < limit; pass++)
        {
            if (HasEdge(target))
                return true;

            bool flipped = false;
            int pendingTri = -1;
            int pendingOther = -1;
            int2 pendingEdge = default;
            int2 pendingDiagonal = default;
            for (int i = 0; i < triangles.Length && !flipped; i++)
            {
                int3 tri = triangles[i];
                for (int e = 0; e < 3; e++)
                {
                    int2 edge = new(tri[e], tri[(e + 1) % 3]);
                    if (!Intersects(edge, target) || fixedEdges.Contains(Key(edge)))
                        continue;
                    int other = FindOpposite(edge, i + 1, out int opposite);
                    int2 diagonal = new(tri[(e + 2) % 3], opposite);
                    if (other < 0 || !Intersects(edge, diagonal))
                        continue;
                    if (Intersects(diagonal, target))
                    {
                        if (i != pendingOther && other != pendingTri)
                        {
                            pendingTri = i;
                            pendingOther = other;
                            pendingEdge = edge;
                            pendingDiagonal = diagonal;
                        }
                        continue;
                    }
                    Flip(i, other, edge, diagonal);
                    flipped = true;
                    break;
                }
            }

            if (!flipped)
            {
                if (pendingTri < 0)
                    return false;
                Flip(pendingTri, pendingOther, pendingEdge, pendingDiagonal);
            }
        }
        return false;
    }

    private void RestoreDelaunay(NativeParallelHashSet<int2> fixedEdges)
    {
        bool flipped;
        do
        {
            flipped = false;
            for (int i = 0; i < triangles.Length; i++)
            {
                int3 triangle = triangles[i];
                for (int e = 0; e < 3; e++)
                {
                    int2 edge = new(triangle[e], triangle[(e + 1) % 3]);
                    if (fixedEdges.Contains(Key(edge)))
                        continue;
                    int other = FindOpposite(edge, i + 1, out int opposite);
                    int2 diagonal = new(triangle[(e + 2) % 3], opposite);
                    if (other < 0 || InCircle(triangle, opposite) <= 1e-9 || !Intersects(edge, diagonal))
                        continue;
                    Flip(i, other, edge, diagonal);
                    flipped = true;
                    break;
                }
            }
        } while (flipped);
    }

    private void Flip(int i, int other, int2 edge, int2 diagonal)
    {
        triangles[i] = Orient(diagonal.x, diagonal.y, edge.x);
        triangles[other] = Orient(diagonal.y, diagonal.x, edge.y);
    }
}
