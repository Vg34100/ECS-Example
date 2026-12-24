using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>
    /// PIP &amp; MOTE's backdrop numbers: a sky gradient and two rolling hill bands scrolling at a fraction of the camera
    /// (screen space, 1280x720 virtual). Round 3: the bands are <see cref="ParallaxSkyline"/> strips anchored to the band,
    /// replacing round 2's blocks whose heights were picked relative to the wrap point (the skyline jumped by two blocks
    /// every 550 px of camera travel for the near band and every 1600 px for the far one).
    /// </summary>
    public static class PipBackdrop
    {
        public readonly struct Band
        {
            public readonly float Parallax;
            public readonly int BaseY;
            public readonly float Amplitude, Period;
            public readonly int Seed;
            public Band(float parallax, int baseY, float amplitude, float period, int seed) { Parallax = parallax; BaseY = baseY; Amplitude = amplitude; Period = period; Seed = seed; }
        }

        public const int ViewWidth = 1280;
        /// <summary>Strip width in virtual pixels (chunky, pixel-art steps).</summary>
        public const int StripWidth = 4;
        public const int SkyStep = 16, SkySteps = 46;

        public static readonly Band Far = new Band(0.2f, 470, 95f, 85f, 1);
        public static readonly Band Near = new Band(0.4f, 540, 70f, 55f, 4);
        /// <summary>Round 4: a third band between the two (trees / spires drawn on it per theme).</summary>
        public static readonly Band Mid = new Band(0.3f, 505, 80f, 70f, 7);

        public static void Strips(in Band band, float cameraX, List<ParallaxSkyline.Strip> into)
        {
            var b = band;
            ParallaxSkyline.Strips(cameraX * b.Parallax, ViewWidth, StripWidth, x => ParallaxSkyline.RollingHills(x, b.Period, b.Amplitude, b.Seed), into);
        }
    }
}
