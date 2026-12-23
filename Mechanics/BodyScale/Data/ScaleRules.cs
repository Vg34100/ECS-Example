using System;
using ECS_Base.Mechanics.BodyScale.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BodyScale.Data
{
    /// <summary>Resizing a body's box (it keeps its feet: bottom center) and finding room to grow back.</summary>
    public static class ScaleRules
    {
        /// <summary>The box resized to <paramref name="size"/>, keeping the bottom center where it was.</summary>
        public static Rectangle Resize(Rectangle box, Point size)
        {
            int cx = box.Center.X, bottom = box.Bottom;
            return new Rectangle(cx - size.X / 2, bottom - size.Y, size.X, size.Y);
        }

        /// <summary>
        /// Room to grow from <paramref name="small"/> to <paramref name="size"/>: first at the feet, then nudged up to
        /// <paramref name="maxNudge"/> px in each direction (nearest first). False when nothing fits.
        /// </summary>
        public static bool TryGrow(Rectangle small, Point size, Func<Rectangle, bool> fits, out Rectangle grown, int maxNudge = 8)
        {
            var at = Resize(small, size);
            for (int n = 0; n <= maxNudge; n++)
                foreach (var d in new[] { new Point(0, 0), new Point(0, -n), new Point(-n, 0), new Point(n, 0), new Point(0, n), new Point(-n, -n), new Point(n, -n), new Point(-n, n), new Point(n, n) })
                {
                    if (n == 0 && d != Point.Zero) continue;
                    var r = new Rectangle(at.X + d.X, at.Y + d.Y, at.Width, at.Height);
                    if (r.Contains(small.Center) && fits(r)) { grown = r; return true; }
                }
            grown = small;
            return false;
        }

        /// <summary>Switches size if the cooldown allows. True when it changed.</summary>
        public static bool TryToggle(ref BodyScaleComponent state, float cooldown)
        {
            if (state.Cooldown > 0f) return false;
            state.Small = !state.Small;
            state.Cooldown = cooldown;
            state.SinceChange = 0f;
            return true;
        }

        public static void Tick(ref BodyScaleComponent state, float dt)
        {
            state.Cooldown = Math.Max(0f, state.Cooldown - dt);
            state.SinceChange += dt;
        }
    }
}
