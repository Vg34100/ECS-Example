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
        /// caves and the ending override it. The time of day then grades it (<see cref="Day"/>); caves feel it less.
        /// </summary>
        public static PostProcessProfile Target(float altitude01, bool inCave, bool ending, float timeOfDay = .5f)
        {
            if (ending) return Sunset;
            var place = inCave ? Cave : PostProcessProfile.Lerp(Lowland, Highland, Math.Clamp((altitude01 - .15f) / .6f, 0f, 1f));
            var (grade, weight) = DayGrade(timeOfDay);
            return PostProcessProfile.Lerp(place, grade, weight * (inCave ? CaveDayInfluence : 1f));
        }

        // ------------------------------------------------------------------ time of day

        /// <summary>One point of the day: the grade it pulls toward and how hard, plus the sky colors and the light.</summary>
        public sealed class DayKey
        {
            public float Time;
            public PostProcessProfile Grade;
            /// <summary>0 = plain daylight look, 1 = fully this grade.</summary>
            public float Weight;
            public Color SkyTop, SkyBottom;
            /// <summary>How much the sky colors replace the daylight sky (0 at midday).</summary>
            public float SkyWeight;
            /// <summary>Stars in the sky (0..1).</summary>
            public float Stars;
        }

        /// <summary>How much of the time-of-day grade reaches into caves (they are dark anyway).</summary>
        public const float CaveDayInfluence = .3f;

        public static PostProcessProfile Night => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(132, 146, 196),
            Lift = new Color(6, 8, 22),
            GradientTop = new Color(20, 30, 80, 70),
            GradientBottom = new Color(10, 14, 40, 50),
            HazeColor = new Color(50, 64, 110), HazeAmount = .65f,
            VignetteColor = new Color(6, 8, 24), VignetteStrength = .5f, VignetteStart = .4f,
            GlowStrength = 1.9f,
        };

        public static PostProcessProfile Dawn => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(255, 228, 222),
            Lift = new Color(14, 8, 20),
            GradientTop = new Color(255, 176, 160, 64),
            GradientBottom = new Color(90, 70, 130, 40),
            HazeColor = new Color(236, 204, 212), HazeAmount = .7f,
            VignetteColor = new Color(50, 30, 60), VignetteStrength = .36f, VignetteStart = .48f,
            GlowStrength = 1.2f,
        };

        public static PostProcessProfile Dusk => new PostProcessProfile
        {
            PixelScale = HikeLookPixels,
            Tint = new Color(255, 204, 176),
            Lift = new Color(18, 6, 18),
            GradientTop = new Color(255, 130, 90, 76),
            GradientBottom = new Color(80, 36, 100, 64),
            HazeColor = new Color(244, 170, 150), HazeAmount = .7f,
            VignetteColor = new Color(52, 18, 40), VignetteStrength = .42f, VignetteStart = .45f,
            GlowStrength = 1.4f,
        };

        /// <summary>The day, as keyframes (sorted by time; the last blends into the first across midnight).</summary>
        public static readonly DayKey[] Day =
        {
            new DayKey { Time = .00f, Grade = Night, Weight = 1f, SkyTop = new Color(12, 16, 44), SkyBottom = new Color(36, 46, 90), SkyWeight = 1f, Stars = 1f },
            new DayKey { Time = .20f, Grade = Night, Weight = 1f, SkyTop = new Color(16, 22, 56), SkyBottom = new Color(50, 56, 104), SkyWeight = 1f, Stars = .9f },
            new DayKey { Time = .27f, Grade = Dawn, Weight = .8f, SkyTop = new Color(96, 110, 180), SkyBottom = new Color(250, 186, 160), SkyWeight = .9f, Stars = 0f },
            new DayKey { Time = .36f, Grade = Lowland, Weight = 0f, SkyTop = new Color(70, 120, 196), SkyBottom = new Color(176, 214, 238), SkyWeight = 0f },
            new DayKey { Time = .64f, Grade = Lowland, Weight = 0f, SkyTop = new Color(70, 120, 196), SkyBottom = new Color(176, 214, 238), SkyWeight = 0f },
            new DayKey { Time = .74f, Grade = Dusk, Weight = .85f, SkyTop = new Color(110, 80, 150), SkyBottom = new Color(255, 150, 100), SkyWeight = .95f, Stars = .1f },
            new DayKey { Time = .82f, Grade = Night, Weight = 1f, SkyTop = new Color(16, 20, 54), SkyBottom = new Color(60, 50, 100), SkyWeight = 1f, Stars = .8f },
        };

        private static readonly float[] DayTimes = Array.ConvertAll(Day, k => k.Time);

        /// <summary>The time-of-day grade and its weight at <paramref name="time01"/>.</summary>
        public static (PostProcessProfile grade, float weight) DayGrade(float time01)
        {
            var (a, b, k) = ECS_Base.Mechanics.DayCycle.Data.TimeOfDay.Keys(DayTimes, time01);
            var ka = Day[a]; var kb = Day[b];
            // Blend toward whichever end has the stronger grade so daylight keys (weight 0) do not wash it out.
            var grade = ka.Weight <= 0f ? kb.Grade : kb.Weight <= 0f ? ka.Grade : PostProcessProfile.Lerp(ka.Grade, kb.Grade, k);
            return (grade, MathHelper.Lerp(ka.Weight, kb.Weight, k));
        }

        /// <summary>Sky colors (top, bottom), how much they replace the daylight sky, and how many stars show.</summary>
        public static (Color top, Color bottom, float weight, float stars) DaySky(float time01)
        {
            var (a, b, k) = ECS_Base.Mechanics.DayCycle.Data.TimeOfDay.Keys(DayTimes, time01);
            var ka = Day[a]; var kb = Day[b];
            return (Color.Lerp(ka.SkyTop, kb.SkyTop, k), Color.Lerp(ka.SkyBottom, kb.SkyBottom, k),
                MathHelper.Lerp(ka.SkyWeight, kb.SkyWeight, k), MathHelper.Lerp(ka.Stars, kb.Stars, k));
        }

        // ------------------------------------------------------------------ terrain surface detail

        /// <summary>Numbers for <see cref="Presentation.HikeTerrainPainter"/> (chances are per 100, speckles per 1000).</summary>
        public sealed class SurfaceLook
        {
            public readonly int CapDepth = 4, CapWobble = 2, SoilDepth = 4, StrataHeight = 14;
            public readonly int BladeChance = 18, TuftChance = 34, TuftHeight = 3, PebbleChance = 22, SpeckleLight = 14, SpeckleDark = 18;
            public readonly float CreviceDarken = .2f, EdgeLight = .16f, RegionRockMix = .5f, AltitudeShift = .35f, TopWarmth = .12f;
            public readonly Color HighRockTint = new Color(170, 186, 214), LowTopTint = new Color(200, 170, 90);
        }

        public static readonly SurfaceLook Surface = new SurfaceLook();

        // ------------------------------------------------------------------ lights

        /// <summary>A lit campfire's glow (round 3: smaller and softer, it used to wash out the screen).</summary>
        public const float CampfireGlowRadius = 84f;
        public static readonly Color CampfireGlow = new Color(255, 150, 70) * .38f;

        /// <summary>Seconds to ease most of the way to a new look (walking into a cave, reaching the top).</summary>
        public const float EaseSeconds = .8f;
    }
}
