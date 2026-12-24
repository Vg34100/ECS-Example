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
    public enum PixelUiMode { Auto, Off, On }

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

        /// <summary>
        /// When above 0: draw the scene at about this many lines instead of <see cref="PixelScale"/> (whole output pixels
        /// per scene pixel, so 1080 output lines and 240 asked = 4x = 270 lines).
        /// </summary>
        public int SceneLines;

        /// <summary>CPU color pass on the small scene (see <see cref="PostProcessColor"/>): 1 = unchanged.</summary>
        public float Contrast = 1f, Saturation = 1f;
        /// <summary>Levels per color channel (0 = full 8-bit color; 32 = 5 bits like a 16-bit frame buffer).</summary>
        public int ColorLevels;
        /// <summary>Ordered (4x4 Bayer) dither strength, in color-level steps (0 = off, 1 = one full step).</summary>
        public float Dither;

        /// <summary>
        /// Pixel UI: Auto (default) = when the scene is drawn chunky (2+ output pixels per scene pixel), everything drawn
        /// after the scene (HUD, menus, dialogue, map) goes through the low-res UI layer with the pixel font
        /// (see <see cref="PixelUiLayer"/>). Off = sharp UI. On = always.
        /// </summary>
        public PixelUiMode PixelUi = PixelUiMode.Auto;

        /// <summary>True when the CPU color pass has anything to do.</summary>
        public bool NeedsColorPass => ColorLevels > 1 || MathF.Abs(Contrast - 1f) > .001f || MathF.Abs(Saturation - 1f) > .001f;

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
                SceneLines = t < .5f ? a.SceneLines : b.SceneLines,
                Contrast = MathHelper.Lerp(a.Contrast, b.Contrast, t),
                Saturation = MathHelper.Lerp(a.Saturation, b.Saturation, t),
                ColorLevels = t < .5f ? a.ColorLevels : b.ColorLevels,
                Dither = MathHelper.Lerp(a.Dither, b.Dither, t),
                PixelUi = t < .5f ? a.PixelUi : b.PixelUi,
            };
        }

        /// <summary>No post-processing at all (full resolution, no grade): the "before" look.</summary>
        public static PostProcessProfile Off => new PostProcessProfile
        {
            PixelScale = 1, HazeAmount = 0f, VignetteStrength = 0f, GlowStrength = 0f,
        };
    }
}
