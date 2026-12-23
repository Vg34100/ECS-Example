using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.PostProcess
{
    /// <summary>
    /// The CPU color pass of <see cref="PostProcessStack"/> on a small (low-resolution) frame: saturation, contrast, then an
    /// ordered 4x4 Bayer dither into a reduced number of color levels per channel (the 16-bit frame buffer look).
    /// Pure function over a pixel array, so it is testable without a GPU.
    /// </summary>
    public static class PostProcessColor
    {
        /// <summary>4x4 Bayer matrix, values 0..15.</summary>
        private static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>Threshold of the Bayer cell at (x, y), centered: -0.5 .. +0.47.</summary>
        public static float Threshold(int x, int y) => (Bayer[(y & 3) * 4 + (x & 3)] + .5f) / 16f - .5f;

        public static void Apply(Color[] pixels, int width, int height, PostProcessProfile p)
        {
            if (pixels == null || p == null || !p.NeedsColorPass) return;
            float sat = p.Saturation, con = p.Contrast;
            int levels = p.ColorLevels > 1 ? Math.Min(p.ColorLevels, 256) : 0;
            float step = levels > 0 ? 255f / (levels - 1) : 0f;
            float dither = levels > 0 ? p.Dither : 0f;
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    var c = pixels[row + x];
                    float r = c.R, g = c.G, b = c.B;
                    if (sat != 1f)
                    {
                        float l = r * .299f + g * .587f + b * .114f;
                        r = l + (r - l) * sat; g = l + (g - l) * sat; b = l + (b - l) * sat;
                    }
                    if (con != 1f)
                    {
                        r = (r - 128f) * con + 128f; g = (g - 128f) * con + 128f; b = (b - 128f) * con + 128f;
                    }
                    if (levels > 0)
                    {
                        float d = dither != 0f ? Threshold(x, y) * dither : 0f;
                        r = MathF.Round(Math.Clamp(r, 0f, 255f) / step + d) * step;
                        g = MathF.Round(Math.Clamp(g, 0f, 255f) / step + d) * step;
                        b = MathF.Round(Math.Clamp(b, 0f, 255f) / step + d) * step;
                    }
                    pixels[row + x] = new Color((byte)Math.Clamp((int)(r + .5f), 0, 255), (byte)Math.Clamp((int)(g + .5f), 0, 255), (byte)Math.Clamp((int)(b + .5f), 0, 255), c.A);
                }
            }
        }
    }
}
