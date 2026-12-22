using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.PostProcess
{
    /// <summary>
    /// One look for <see cref="PostProcessStack"/>, as data: how chunky the pixels are, a color grade (tint, lift and a
    /// top/bottom gradient), depth haze for background layers, a soft vignette and how strong light glows are.
    /// Profiles blend (<see cref="Lerp"/>), so a game can ease between looks per area or time of day.
    /// Everything works with SpriteBatch and one render target (no shader).
    /// </summary>
    public sealed class PostProcessProfile
    {
        /// <summary>
        /// About how many virtual (1280x720) pixels one scene pixel covers: 1 = full resolution, 3 = the scene is drawn at
        /// a third of the size and scaled up with nearest filtering (rounded to whole output pixels).
        /// </summary>
        public int PixelScale = 2;

        /// <summary>Multiplies the whole scene (white = unchanged).</summary>
        public Color Tint = Color.White;
        /// <summary>Added to the whole scene (lifts the shadows; transparent black = unchanged).</summary>
        public Color Lift = Color.Transparent;
        /// <summary>Blended over the scene from the top of the frame to the bottom (alpha = strength).</summary>
        public Color GradientTop = Color.Transparent, GradientBottom = Color.Transparent;

        /// <summary>Haze color and how much of it a layer at depth 1 (the far sky) takes; depth 0 = the playfield.</summary>
        public Color HazeColor = new Color(200, 220, 235);
        public float HazeAmount = .5f;

        /// <summary>Edge darkening: color and strength (0 = off) and where it starts (0 = center, 1 = corners).</summary>
        public Color VignetteColor = new Color(20, 16, 30);
        public float VignetteStrength = .35f;
        public float VignetteStart = .45f;

        /// <summary>Scales every light glow (0 = no glows).</summary>
        public float GlowStrength = 1f;

        /// <summary>A color after haze for a layer at <paramref name="depth"/> (0 near .. 1 far).</summary>
        public Color Haze(Color color, float depth)
        {
            float k = Math.Clamp(depth, 0f, 1f) * HazeAmount;
            var c = Color.Lerp(color, HazeColor, k);
            c.A = color.A;
            return c;
        }

        public PostProcessProfile Clone() => (PostProcessProfile)MemberwiseClone();

        /// <summary>A blend of two profiles (pixel scale snaps to the nearer one).</summary>
        public static PostProcessProfile Lerp(PostProcessProfile a, PostProcessProfile b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return new PostProcessProfile
            {
                PixelScale = t < .5f ? a.PixelScale : b.PixelScale,
                Tint = Color.Lerp(a.Tint, b.Tint, t),
                Lift = Color.Lerp(a.Lift, b.Lift, t),
                GradientTop = Color.Lerp(a.GradientTop, b.GradientTop, t),
                GradientBottom = Color.Lerp(a.GradientBottom, b.GradientBottom, t),
                HazeColor = Color.Lerp(a.HazeColor, b.HazeColor, t),
                HazeAmount = MathHelper.Lerp(a.HazeAmount, b.HazeAmount, t),
                VignetteColor = Color.Lerp(a.VignetteColor, b.VignetteColor, t),
                VignetteStrength = MathHelper.Lerp(a.VignetteStrength, b.VignetteStrength, t),
                VignetteStart = MathHelper.Lerp(a.VignetteStart, b.VignetteStart, t),
                GlowStrength = MathHelper.Lerp(a.GlowStrength, b.GlowStrength, t),
            };
        }

        /// <summary>No post-processing at all (full resolution, no grade): the "before" look.</summary>
        public static PostProcessProfile Off => new PostProcessProfile
        {
            PixelScale = 1, HazeAmount = 0f, VignetteStrength = 0f, GlowStrength = 0f,
        };
    }
}
