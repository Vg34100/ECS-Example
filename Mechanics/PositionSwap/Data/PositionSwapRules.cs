using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PositionSwap.Data
{
    /// <summary>
    /// Trading places: two bodies exchange centers. A swap only happens when each body fits at the other's spot
    /// (the game supplies the fit test: walls, pits, water...). Also the bolt's stepping (small sub-steps so a fast bolt
    /// never skips a thin target). No game types.
    /// </summary>
    public static class PositionSwapRules
    {
        /// <summary>
        /// Top-lefts after a swap of boxes <paramref name="a"/> and <paramref name="b"/> (centers exchanged), or false if
        /// either would not fit (<paramref name="aFits"/> / <paramref name="bFits"/> get the box each would occupy).
        /// </summary>
        public static bool TrySwap(Rectangle a, Rectangle b, Func<Rectangle, bool> aFits, Func<Rectangle, bool> bFits, out Point aTopLeft, out Point bTopLeft)
        {
            var aNew = new Rectangle(b.Center.X - a.Width / 2, b.Center.Y - a.Height / 2, a.Width, a.Height);
            var bNew = new Rectangle(a.Center.X - b.Width / 2, a.Center.Y - b.Height / 2, b.Width, b.Height);
            aTopLeft = aNew.Location;
            bTopLeft = bNew.Location;
            return (aFits == null || aFits(aNew)) && (bFits == null || bFits(bNew));
        }

        /// <summary>Sub-steps for one frame of bolt flight (each at most <paramref name="maxStep"/> pixels).</summary>
        public static int SubSteps(float distance, float maxStep = 4f) => Math.Max(1, (int)MathF.Ceiling(distance / maxStep));
    }
}
