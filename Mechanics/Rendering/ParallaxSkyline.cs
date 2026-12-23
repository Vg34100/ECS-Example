using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// A scrolling skyline band (hills, dunes, rooftops) for parallax backdrops, as vertical strips anchored to the
    /// LAYER's own coordinates: a strip's height depends only on its index, never on the scroll, so the skyline slides
    /// smoothly and never reshuffles when the scroll wraps. Strips sit on whole pixels and always cover the view with no
    /// gaps, for any scroll (negative or huge too). Pure: no drawing, easy to test.
    /// </summary>
    public static class ParallaxSkyline
    {
        public readonly struct Strip
        {
            /// <summary>Strip number in layer space (stable while scrolling).</summary>
            public readonly long Index;
            /// <summary>Screen x of the left edge (whole pixels).</summary>
            public readonly int X;
            public readonly int Width;
            /// <summary>Height above the band's base line (whole pixels).</summary>
            public readonly int Height;
            public Strip(long index, int x, int width, int height) { Index = index; X = x; Width = width; Height = height; }
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the strips covering screen x 0..<paramref name="viewWidth"/> at layer scroll
        /// <paramref name="scroll"/> (rounded to a whole pixel). <paramref name="heightAt"/> gets the layer x of the
        /// strip's center.
        /// </summary>
        public static void Strips(float scroll, int viewWidth, int stripWidth, Func<double, float> heightAt, List<Strip> into)
        {
            into.Clear();
            if (stripWidth <= 0 || viewWidth <= 0) return;
            long s = (long)Math.Round((double)scroll);
            long first = FloorDiv(s, stripWidth);
            for (long k = first; ; k++)
            {
                long left = k * stripWidth - s;
                if (left >= viewWidth) break;
                int h = (int)Math.Round(heightAt((k + 0.5) * stripWidth));
                into.Add(new Strip(k, (int)left, stripWidth, Math.Max(0, h)));
            }
        }

        /// <summary>
        /// Gentle rolling hills: <paramref name="amplitude"/> times a mix of two slow waves (0.35..1), repeating about
        /// every few <paramref name="period"/>s. <paramref name="seed"/> shifts the phase so two bands differ.
        /// </summary>
        public static float RollingHills(double x, float period, float amplitude, int seed)
        {
            double u = x / Math.Max(1f, period);
            double a = Math.Sin(u * 1.0 + seed * 1.7);
            double b = Math.Sin(u * 2.3 + seed * 0.9 + 1.3);
            double c = Math.Sin(u * 0.37 + seed * 2.1);
            double mix = 0.675 + 0.2 * a + 0.08 * b + 0.045 * c; // 0.35 .. 1.0
            return (float)(amplitude * mix);
        }

        private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    }
}
