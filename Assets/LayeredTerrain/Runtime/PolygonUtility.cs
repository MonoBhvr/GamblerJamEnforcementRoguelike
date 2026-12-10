using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.LayeredTerrain
{
    public static class PolygonUtility
    {
        public static float SignedAreaXZ(IList<Vector2> points)
        {
            if (points == null || points.Count < 3)
                return 0f;
            float sum = 0f;
            for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
                sum += points[j].x * points[i].y - points[i].x * points[j].y;
            return sum * 0.5f;
        }

        public static void OrientClockwiseXZ(List<Vector2> points)
        {
            if (SignedAreaXZ(points) > 0f)
                points.Reverse();
        }

        public static void Sanitize(List<Vector2> points, float minDistance)
        {
            if (points == null)
                return;
            float minSquared = minDistance * minDistance;
            for (int i = points.Count - 1; i >= 0 && points.Count > 1; i--)
            {
                var next = points[(i + 1) % points.Count];
                if ((points[i] - next).sqrMagnitude <= minSquared)
                    points.RemoveAt(i);
            }
        }

        public static void Inset(List<Vector2> points, float distance)
        {
            int count = points.Count;
            if (count < 3)
                return;
            bool counterClockwise = SignedAreaXZ(points) >= 0f;
            var result = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var previous = points[(i + count - 1) % count];
                var current = points[i];
                var next = points[(i + 1) % count];
                var d0 = (current - previous).normalized;
                var d1 = (next - current).normalized;
                var n0 = counterClockwise ? new Vector2(-d0.y, d0.x) : new Vector2(d0.y, -d0.x);
                var n1 = counterClockwise ? new Vector2(-d1.y, d1.x) : new Vector2(d1.y, -d1.x);
                var miter = n0 + n1;
                if (miter.sqrMagnitude < 1e-6f)
                    miter = n0;
                else
                    miter.Normalize();
                float scale = Mathf.Max(0.3f, Vector2.Dot(miter, n0));
                result[i] = current + miter * (distance / scale);
            }
            for (int i = 0; i < count; i++)
                points[i] = result[i];
        }

        public static bool Contains(IList<Vector2> points, Vector2 point)
        {
            if (points == null || points.Count < 3)
                return false;
            bool inside = false;
            for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            {
                var a = points[j];
                var b = points[i];
                if (a.y > point.y != b.y > point.y &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        public static Vector2 Centroid(IList<Vector2> points)
        {
            if (points == null || points.Count == 0)
                return Vector2.zero;
            if (points.Count < 3)
            {
                var sum = Vector2.zero;
                for (int i = 0; i < points.Count; i++)
                    sum += points[i];
                return sum / points.Count;
            }
            Vector2 centroid = Vector2.zero;
            float area = 0f;
            for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            {
                float cross = points[j].x * points[i].y - points[i].x * points[j].y;
                area += cross;
                centroid += (points[j] + points[i]) * cross;
            }
            if (Mathf.Abs(area) < 1e-7f)
                return (Min(points) + Max(points)) * 0.5f;
            return centroid / (3f * area);
        }

        public static Rect Bounds(IList<Vector2> points)
        {
            if (points == null || points.Count == 0)
                return new Rect(0, 0, 0, 0);
            var min = points[0];
            var max = points[0];
            for (int i = 1; i < points.Count; i++)
            {
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Vector2 Min(IList<Vector2> points)
        {
            var value = points[0];
            for (int i = 1; i < points.Count; i++)
                value = Vector2.Min(value, points[i]);
            return value;
        }

        private static Vector2 Max(IList<Vector2> points)
        {
            var value = points[0];
            for (int i = 1; i < points.Count; i++)
                value = Vector2.Max(value, points[i]);
            return value;
        }

        public static bool Triangulate(IList<Vector2> points, List<int> indices)
        {
            indices.Clear();
            int count = points.Count;
            if (count < 3)
                return false;
            float area = SignedAreaXZ(points);
            if (Mathf.Abs(area) < 1e-6f)
                return false;
            float orientation = area > 0f ? 1f : -1f;
            var remaining = new List<int>(count);
            for (int i = 0; i < count; i++)
                remaining.Add(i);
            int guard = 0;
            int maxGuard = count * count + 8;
            while (remaining.Count > 3 && guard++ < maxGuard)
            {
                bool clipped = false;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int previous = remaining[(i + remaining.Count - 1) % remaining.Count];
                    int current = remaining[i];
                    int next = remaining[(i + 1) % remaining.Count];
                    var a = points[previous];
                    var b = points[current];
                    var c = points[next];
                    float cross = Cross(a, b, c) * orientation;
                    if (cross <= 1e-7f)
                        continue;
                    bool blocked = false;
                    for (int k = 0; k < remaining.Count; k++)
                    {
                        int index = remaining[k];
                        if (index == previous || index == current || index == next)
                            continue;
                        if (InTriangle(points[index], a, b, c))
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked)
                        continue;
                    indices.Add(previous);
                    indices.Add(current);
                    indices.Add(next);
                    remaining.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                    break;
            }
            if (remaining.Count == 3)
            {
                indices.Add(remaining[0]);
                indices.Add(remaining[1]);
                indices.Add(remaining[2]);
            }
            return indices.Count >= 3;
        }

        public static float Cross(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        public static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float ab = Cross(a, b, p);
            float bc = Cross(b, c, p);
            float ca = Cross(c, a, p);
            return (ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f);
        }

        public static Vector2 InwardNormal(IList<Vector2> points, Vector2 a, Vector2 b)
        {
            var midpoint = (a + b) * 0.5f;
            var edge = b - a;
            var candidate = new Vector2(edge.y, -edge.x);
            if (candidate.sqrMagnitude < 1e-10f)
                return Vector2.zero;
            candidate.Normalize();
            return Contains(points, midpoint + candidate * 0.05f) ? candidate : -candidate;
        }

        public static int ClosestPoint(IList<Vector2> points, Vector2 position, out float distance)
        {
            distance = float.MaxValue;
            int best = -1;
            for (int i = 0; i < points.Count; i++)
            {
                float current = (points[i] - position).sqrMagnitude;
                if (current < distance)
                {
                    distance = current;
                    best = i;
                }
            }
            distance = Mathf.Sqrt(distance);
            return best;
        }

        public static bool ClosestEdge(IList<Vector2> points, Vector2 position, out int edge,
            out float distance, out Vector2 projected)
        {
            edge = -1;
            distance = float.MaxValue;
            projected = position;
            for (int i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                var segment = b - a;
                float length = segment.sqrMagnitude;
                float t = length <= 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(position - a, segment) / length);
                var candidate = a + segment * t;
                float current = (candidate - position).magnitude;
                if (current < distance)
                {
                    distance = current;
                    edge = i;
                    projected = candidate;
                }
            }
            return edge >= 0;
        }
    }
}
