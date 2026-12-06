using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Collision
{
    /// <summary>Point / segment distances for swept tests (graze bands, debris that stops shots).</summary>
    public static class SegmentMath
    {
        /// <summary>Closest point to <paramref name="point"/> on the segment a-b.</summary>
        public static Vector2 ClosestPoint(Vector2 a, Vector2 b, Vector2 point)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.LengthSquared();
            if (lengthSq < 1e-6f) return a;
            float t = Math.Clamp(Vector2.Dot(point - a, ab) / lengthSq, 0f, 1f);
            return a + ab * t;
        }

        public static float PointDistance(Vector2 a, Vector2 b, Vector2 point) => Vector2.Distance(ClosestPoint(a, b, point), point);

        /// <summary>Shortest distance between segments p0-p1 and q0-q1 (0 when they cross); <paramref name="onQ"/> is the closest point on q.</summary>
        public static float SegmentDistance(Vector2 p0, Vector2 p1, Vector2 q0, Vector2 q1, out Vector2 onQ)
        {
            if (TryIntersect(p0, p1, q0, q1, out var crossing)) { onQ = crossing; return 0f; }
            float best = float.MaxValue;
            Vector2 bestPoint = q0;
            Vector2 c;
            float d;
            c = ClosestPoint(q0, q1, p0); d = Vector2.Distance(c, p0); if (d < best) { best = d; bestPoint = c; }
            c = ClosestPoint(q0, q1, p1); d = Vector2.Distance(c, p1); if (d < best) { best = d; bestPoint = c; }
            c = ClosestPoint(p0, p1, q0); d = Vector2.Distance(c, q0); if (d < best) { best = d; bestPoint = q0; }
            c = ClosestPoint(p0, p1, q1); d = Vector2.Distance(c, q1); if (d < best) { best = d; bestPoint = q1; }
            onQ = bestPoint;
            return best;
        }

        /// <summary>True when segments p0-p1 and q0-q1 cross (touching counts).</summary>
        public static bool TryIntersect(Vector2 p0, Vector2 p1, Vector2 q0, Vector2 q1, out Vector2 point)
        {
            point = Vector2.Zero;
            Vector2 r = p1 - p0, s = q1 - q0;
            float denominator = r.X * s.Y - r.Y * s.X;
            if (MathF.Abs(denominator) < 1e-6f) return false;
            Vector2 qp = q0 - p0;
            float t = (qp.X * s.Y - qp.Y * s.X) / denominator;
            float u = (qp.X * r.Y - qp.Y * r.X) / denominator;
            if (t < 0f || t > 1f || u < 0f || u > 1f) return false;
            point = p0 + r * t;
            return true;
        }
    }
}
