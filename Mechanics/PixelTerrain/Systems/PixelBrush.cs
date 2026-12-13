using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>
    /// Brush shapes for pixel terrain edits. A capsule (a round brush swept from <c>from</c> to <c>to</c>) carves a
    /// clean round-ended tunnel along an aim; a radius of r covers pixels whose centre is within r + 0.5 of the
    /// segment, so small brushes still look round. Cells are listed in a caller-owned buffer (no allocation).
    /// </summary>
    public static class PixelBrush
    {
        /// <summary>Fills <paramref name="into"/> with every pixel within <paramref name="radius"/> of the segment, and returns the count.</summary>
        public static int Capsule(Vector2 from, Vector2 to, float radius, List<Point> into)
        {
            into.Clear();
            float reach = radius + 0.5f;
            float reachSq = reach * reach;
            int x0 = (int)MathF.Floor(Math.Min(from.X, to.X) - reach), x1 = (int)MathF.Ceiling(Math.Max(from.X, to.X) + reach);
            int y0 = (int)MathF.Floor(Math.Min(from.Y, to.Y) - reach), y1 = (int)MathF.Ceiling(Math.Max(from.Y, to.Y) + reach);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (DistanceSqToSegment(new Vector2(x + 0.5f, y + 0.5f), from, to) <= reachSq)
                        into.Add(new Point(x, y));
            return into.Count;
        }

        /// <summary>Pixels in the band just outside the capsule (distance r+0.5 .. r+0.5+<paramref name="width"/>): where spurs and specks are left behind.</summary>
        public static int Rim(Vector2 from, Vector2 to, float radius, float width, List<Point> into)
        {
            into.Clear();
            float inner = radius + 0.5f, outer = inner + width;
            float innerSq = inner * inner, outerSq = outer * outer;
            int x0 = (int)MathF.Floor(Math.Min(from.X, to.X) - outer), x1 = (int)MathF.Ceiling(Math.Max(from.X, to.X) + outer);
            int y0 = (int)MathF.Floor(Math.Min(from.Y, to.Y) - outer), y1 = (int)MathF.Ceiling(Math.Max(from.Y, to.Y) + outer);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = DistanceSqToSegment(new Vector2(x + 0.5f, y + 0.5f), from, to);
                    if (d > innerSq && d <= outerSq) into.Add(new Point(x, y));
                }
            return into.Count;
        }

        public static float DistanceSqToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.LengthSquared();
            if (lengthSq < 0.0001f) return Vector2.DistanceSquared(p, a);
            float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lengthSq, 0f, 1f);
            return Vector2.DistanceSquared(p, a + ab * t);
        }
    }
}
