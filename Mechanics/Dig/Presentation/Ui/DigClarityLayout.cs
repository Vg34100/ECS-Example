using System;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Where the clarity pass's world-attached UI may go in the 1280x720 frame: callout tags and pocket value tags stay
    /// inside the band between the top HUD panels and the bottom ones at the current UI scale (DigClarityTests check
    /// 0.8-1.3), so a tag never covers the satchel, wrist, ledger, belt or prompt.
    /// </summary>
    public static class DigClarityLayout
    {
        public const int NameScale = 2, JobScale = 2, Pad = 10, Stripe = 8, LineGap = 6, Lift = 26;

        /// <summary>The free band at UI scale <paramref name="scale"/> (full width, between the top and bottom panels).</summary>
        public static Rectangle SafeArea(float scale)
        {
            float top = 0f, bottom = 720f;
            foreach (var r in DigHudLayout.All)
            {
                var s = UIScaling.HudRect(r, scale);
                if (r.Center.Y < 360) top = Math.Max(top, s.Y + s.Height);
                else bottom = Math.Min(bottom, s.Y);
            }
            int t = (int)MathF.Ceiling(top) + 8, b = (int)MathF.Floor(bottom) - 8;
            return new Rectangle(16, t, 1248, Math.Max(0, b - t));
        }

        public static Point CalloutSize(string name, string job)
        {
            var n = DigPixelFont.Measure(name, NameScale);
            var j = DigPixelFont.Measure(job, JobScale);
            return new Point((int)Math.Max(n.X, j.X) + Pad * 2 + Stripe, (int)(n.Y + j.Y) + LineGap + Pad * 2);
        }

        /// <summary>A callout tag for the thing at <paramref name="screenPoint"/>: centred over it (or under it when there
        /// is no room above), clamped into the safe band.</summary>
        public static Rectangle CalloutTag(Vector2 screenPoint, Point size, float scale)
        {
            var safe = SafeArea(scale);
            int x = (int)screenPoint.X - size.X / 2;
            int y = (int)screenPoint.Y - Lift - size.Y;
            if (y < safe.Y) y = (int)screenPoint.Y + Lift;
            x = Math.Clamp(x, safe.X, Math.Max(safe.X, safe.Right - size.X));
            y = Math.Clamp(y, safe.Y, Math.Max(safe.Y, safe.Bottom - size.Y));
            return new Rectangle(x, y, size.X, size.Y);
        }

        /// <summary>The small value tag over an on-screen pocket ("GEM CORE ~340").</summary>
        public static Rectangle ValueTag(Vector2 screenPoint, string label, float scale)
        {
            var size = DigPixelFont.Measure(label, 2);
            var r = new Point((int)size.X + 30, (int)size.Y + 10);
            return CalloutTag(screenPoint, r, scale);
        }
    }
}
