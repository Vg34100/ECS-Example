using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TrailLoop.Data
{
    /// <summary>Plain 2D geometry for trail loops: segment crossing, polygon area, point-in-polygon, centroid.</summary>
    public static class TrailLoopGeometry
    {
        /// <summary>
        /// Where segment a1-a2 crosses segment b1-b2 (proper or touching crossing). Parallel / collinear segments do not
        /// count: a trail running back over itself is not a closed shape.
        /// </summary>
        public static bool SegmentIntersection(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2, out Vector2 point)
        {
            point = Vector2.Zero;
            Vector2 r = a2 - a1, s = b2 - b1;
            float denominator = Cross(r, s);
            if (MathF.Abs(denominator) < 1e-6f) return false;
            Vector2 qp = b1 - a1;
            float t = Cross(qp, s) / denominator;
            float u = Cross(qp, r) / denominator;
            if (t < 0f || t > 1f || u < 0f || u > 1f) return false;
            point = a1 + r * t;
            return true;
        }

        /// <summary>Unsigned area (shoelace) of a closed polygon given by its corners in order.</summary>
        public static float Area(IReadOnlyList<Vector2> polygon)
        {
            if (polygon == null || polygon.Count < 3) return 0f;
            float sum = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return MathF.Abs(sum) * .5f;
        }

        /// <summary>Even-odd ray cast: true when <paramref name="point"/> is inside (self-crossing polygons use even-odd).</summary>
        public static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            if (polygon == null || polygon.Count < 3) return false;
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Average of the corners (good enough to place a popup inside a trail loop).</summary>
        public static Vector2 Centroid(IReadOnlyList<Vector2> polygon)
        {
            if (polygon == null || polygon.Count == 0) return Vector2.Zero;
            Vector2 sum = Vector2.Zero;
            foreach (var p in polygon) sum += p;
            return sum / polygon.Count;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }
}
