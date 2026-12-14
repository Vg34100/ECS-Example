using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Outline icons (closed polygons in a [-1, 1] box, e.g. ship silhouettes) fitted for drawing: centred on their own
    /// bounding box and scaled by ONE factor so the longer side spans [-1, 1]. Aspect ratio is always kept, so a tall
    /// outline is never squashed or stretched to fill a square, and an off-centre one sits in the middle of its card.
    /// </summary>
    public static class UIOutlineFit
    {
        private static readonly ConditionalWeakTable<Vector2[], Vector2[]> Cache = new();

        public static Vector2[] Fit(Vector2[] points)
        {
            if (points == null || points.Length < 3) return points;
            if (Cache.TryGetValue(points, out var cached)) return cached;
            var (min, max) = Bounds(points);
            Vector2 centre = (min + max) / 2f;
            float half = Math.Max(max.X - min.X, max.Y - min.Y) / 2f;
            var fitted = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) fitted[i] = half > 0f ? (points[i] - centre) / half : Vector2.Zero;
            Cache.AddOrUpdate(points, fitted);
            return fitted;
        }

        public static (Vector2 min, Vector2 max) Bounds(Vector2[] points)
        {
            Vector2 min = new Vector2(float.MaxValue), max = new Vector2(float.MinValue);
            foreach (var p in points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return (min, max);
        }

        /// <summary>Height over width of an outline's bounding box.</summary>
        public static float Aspect(Vector2[] points)
        {
            var (min, max) = Bounds(points);
            return (max.Y - min.Y) / Math.Max(1e-4f, max.X - min.X);
        }
    }
}
