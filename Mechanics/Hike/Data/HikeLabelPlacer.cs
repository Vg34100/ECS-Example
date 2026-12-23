using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>Finds a spot for a map label that overlaps none placed before it (up, down, then sideways).</summary>
    public static class HikeLabelPlacer
    {
        public static Rectangle Place(IReadOnlyList<Rectangle> placed, Rectangle wanted)
        {
            int h = wanted.Height + 2, w = wanted.Width / 2 + 4;
            var offsets = new[]
            {
                Point.Zero, new Point(0, -h), new Point(0, h), new Point(0, -2 * h), new Point(0, 2 * h),
                new Point(-w, 0), new Point(w, 0), new Point(-w, -h), new Point(w, -h), new Point(0, -3 * h), new Point(0, 3 * h),
            };
            foreach (var o in offsets)
            {
                var r = new Rectangle(wanted.X + o.X, wanted.Y + o.Y, wanted.Width, wanted.Height);
                bool free = true;
                foreach (var p in placed) if (p.Intersects(r)) { free = false; break; }
                if (free) return r;
            }
            return wanted;
        }
    }
}
