using System;
using ECS_Base.Mechanics.Camera.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Data
{
    /// <summary>Pure math of the follow camera (dead zone, region lookup, clamp blending), shared by the system and tests.</summary>
    public static class FollowCameraRules
    {
        /// <summary>Moves <paramref name="focus"/> just enough that <paramref name="target"/> is inside the dead zone.</summary>
        public static Vector2 ApplyDeadZone(Vector2 focus, Vector2 target, Vector2 deadZone)
        {
            if (target.X > focus.X + deadZone.X) focus.X = target.X - deadZone.X;
            if (target.X < focus.X - deadZone.X) focus.X = target.X + deadZone.X;
            if (target.Y > focus.Y + deadZone.Y) focus.Y = target.Y - deadZone.Y;
            if (target.Y < focus.Y - deadZone.Y) focus.Y = target.Y + deadZone.Y;
            return focus;
        }

        /// <summary>Index of the first region containing <paramref name="point"/>, or <paramref name="fallback"/>.</summary>
        public static int RegionAt(Rectangle[] regions, Vector2 point, int fallback)
        {
            if (regions == null) return -1;
            for (int i = 0; i < regions.Length; i++)
                if (regions[i].Contains(point)) return i;
            return fallback;
        }

        /// <summary>
        /// The rectangle the usable view must stay in: the region, grown to at least the usable view size (centered on
        /// the region) and then shifted inside the map bounds.
        /// </summary>
        public static Rectangle ClampRect(Rectangle region, Rectangle bounds, Vector2 usable)
        {
            int w = Math.Max(region.Width, (int)MathF.Ceiling(usable.X));
            int h = Math.Max(region.Height, (int)MathF.Ceiling(usable.Y));
            int x = region.Center.X - w / 2, y = region.Center.Y - h / 2;
            if (region.Width >= w) x = region.X;
            if (region.Height >= h) y = region.Y;
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                x = Math.Clamp(x, bounds.Left, Math.Max(bounds.Left, bounds.Right - w));
                y = Math.Clamp(y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - h));
            }
            return new Rectangle(x, y, w, h);
        }

        public static Rectangle Lerp(Rectangle a, Rectangle b, float t)
        {
            t = t * t * (3f - 2f * t);
            int L(int p, int q) => (int)MathF.Round(p + (q - p) * t);
            return new Rectangle(L(a.X, b.X), L(a.Y, b.Y), L(a.Width, b.Width), L(a.Height, b.Height));
        }

        /// <summary>Camera top-left that centers the usable view on <paramref name="focus"/>, kept inside <paramref name="clamp"/>.</summary>
        public static Vector2 ViewFor(Vector2 focus, Rectangle clamp, Vector2 usable, Vector2 inset)
        {
            float x = focus.X - usable.X / 2f, y = focus.Y - usable.Y / 2f;
            x = clamp.Width <= usable.X ? clamp.Center.X - usable.X / 2f : Math.Clamp(x, clamp.Left, clamp.Right - usable.X);
            y = clamp.Height <= usable.Y ? clamp.Center.Y - usable.Y / 2f : Math.Clamp(y, clamp.Top, clamp.Bottom - usable.Y);
            return new Vector2(x, y) - inset;
        }

        /// <summary>The clamp the camera uses right now (mid-blend: between the old and the new region).</summary>
        public static Rectangle CurrentClamp(in FollowCameraComponent cam)
        {
            var target = TargetClamp(cam);
            if (cam.BlendSeconds <= 0f || cam.BlendElapsed >= cam.BlendSeconds) return target;
            return Lerp(cam.BlendFrom, target, MathHelper.Clamp(cam.BlendElapsed / cam.BlendSeconds, 0f, 1f));
        }

        public static Rectangle TargetClamp(in FollowCameraComponent cam)
        {
            var region = cam.Regions != null && cam.Region >= 0 && cam.Region < cam.Regions.Length ? cam.Regions[cam.Region] : cam.Bounds;
            return ClampRect(region, cam.Bounds, cam.UsableSize);
        }
    }
}
