using System;
using ECS_Base.Mechanics.Rendering.PostProcess;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// HIGHPINE's post-process looks (data for the shared <see cref="PostProcessStack"/>): chunky pixels, a warm soft
    /// grade near the shore that cools and clears as you climb, dim violet caves, and a sunset for the ending.
    /// </summary>
    public static class HikeLook
    {
        /// <summary>Virtual pixels per scene pixel: chunky like a small handheld game, but the UI stays sharp.</summary>
        public const int HikeLookPixels = 3;

        public static PostProcessProfile Lowland => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(255, 249, 238),
            Lift = new Color(6, 4, 8),
            GradientTop = new Color(255, 214, 170, 40),
            GradientBottom = new Color(60, 40, 80, 22),
            HazeColor = new Color(206, 220, 240), HazeAmount = .6f,
            VignetteColor = new Color(44, 28, 56), VignetteStrength = .34f, VignetteStart = .5f,
            GlowStrength = 1f,
        };

        public static PostProcessProfile Highland => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(242, 247, 255),
            Lift = new Color(6, 8, 14),
            GradientTop = new Color(226, 240, 255, 44),
            GradientBottom = new Color(56, 66, 100, 22),
            HazeColor = new Color(222, 234, 250), HazeAmount = .7f,
            VignetteColor = new Color(30, 34, 60), VignetteStrength = .28f, VignetteStart = .55f,
            GlowStrength = .9f,
        };

        public static PostProcessProfile Cave => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(236, 232, 250),
            Lift = new Color(10, 6, 20),
            GradientTop = new Color(18, 16, 40, 50),
            GradientBottom = new Color(10, 8, 24, 40),
            HazeColor = new Color(60, 60, 90), HazeAmount = .4f,
            VignetteColor = new Color(8, 6, 18), VignetteStrength = .55f, VignetteStart = .35f,
            GlowStrength = 1.5f,
        };

        public static PostProcessProfile Sunset => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(255, 228, 204),
            Lift = new Color(22, 8, 22),
            GradientTop = new Color(255, 150, 120, 80),
            GradientBottom = new Color(90, 40, 96, 70),
            HazeColor = new Color(250, 196, 168), HazeAmount = .65f,
            VignetteColor = new Color(56, 20, 44), VignetteStrength = .42f, VignetteStart = .45f,
            GlowStrength = 1.2f,
        };

        /// <summary>
        /// The look the game is heading for: lowland -> highland by altitude (0 at sea level, 1 near the summit),
        /// caves and the ending override it.
        /// </summary>
        public static PostProcessProfile Target(float altitude01, bool inCave, bool ending)
        {
            if (ending) return Sunset;
            if (inCave) return Cave;
            return PostProcessProfile.Lerp(Lowland, Highland, Math.Clamp((altitude01 - .15f) / .6f, 0f, 1f));
        }

        /// <summary>Seconds to ease most of the way to a new look (walking into a cave, reaching the top).</summary>
        public const float EaseSeconds = .8f;
    }
}
