using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.Data
{
    public enum ColorVision { Normal, Protanopia, Deuteranopia, Tritanopia }

    /// <summary>
    /// Color blindness simulation (Machado, Oliveira and Fernandes 2009, full severity, applied in linear RGB) and a CIE76
    /// color difference in Lab, for checking that a game's important colors stay apart. Pure math, no GPU.
    /// </summary>
    public static class ColorVisionSimulation
    {
        private static readonly float[,] Protan =
        {
            { 0.152286f, 1.052583f, -0.204868f },
            { 0.114503f, 0.786281f, 0.099216f },
            { -0.003882f, -0.048116f, 1.051998f },
        };
        private static readonly float[,] Deutan =
        {
            { 0.367322f, 0.860646f, -0.227968f },
            { 0.280085f, 0.672501f, 0.047413f },
            { -0.011820f, 0.042940f, 0.968881f },
        };
        private static readonly float[,] Tritan =
        {
            { 1.255528f, -0.076749f, -0.178779f },
            { -0.078411f, 0.930809f, 0.147602f },
            { 0.004733f, 0.691367f, 0.303900f },
        };

        /// <summary>The 3x3 matrix (linear RGB, row-major) for <paramref name="vision"/>; null for normal vision.</summary>
        public static float[,] Matrix(ColorVision vision) => vision switch
        {
            ColorVision.Protanopia => Protan,
            ColorVision.Deuteranopia => Deutan,
            ColorVision.Tritanopia => Tritan,
            _ => null
        };

        public static Color Simulate(Color color, ColorVision vision)
        {
            var m = Matrix(vision);
            if (m == null) return color;
            float r = ToLinear(color.R / 255f), g = ToLinear(color.G / 255f), b = ToLinear(color.B / 255f);
            float r2 = m[0, 0] * r + m[0, 1] * g + m[0, 2] * b;
            float g2 = m[1, 0] * r + m[1, 1] * g + m[1, 2] * b;
            float b2 = m[2, 0] * r + m[2, 1] * g + m[2, 2] * b;
            return new Color(ToByte(r2), ToByte(g2), ToByte(b2), color.A);
        }

        /// <summary>CIE76 difference between two colors (about 2.3 = just noticeable; under ~15 reads as "the same" at a glance
        /// for small, fast objects).</summary>
        public static float DeltaE(Color a, Color b)
        {
            var (l1, a1, b1) = Lab(a);
            var (l2, a2, b2) = Lab(b);
            return MathF.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
        }

        /// <summary>Relative luminance (WCAG), 0..1.</summary>
        public static float Luminance(Color color) =>
            .2126f * ToLinear(color.R / 255f) + .7152f * ToLinear(color.G / 255f) + .0722f * ToLinear(color.B / 255f);

        /// <summary>WCAG contrast ratio between two colors (1..21).</summary>
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a) + .05f, lb = Luminance(b) + .05f;
            return la > lb ? la / lb : lb / la;
        }

        public static (float L, float A, float B) Lab(Color color)
        {
            float r = ToLinear(color.R / 255f), g = ToLinear(color.G / 255f), b = ToLinear(color.B / 255f);
            float x = (r * .4124f + g * .3576f + b * .1805f) / .95047f;
            float y = r * .2126f + g * .7152f + b * .0722f;
            float z = (r * .0193f + g * .1192f + b * .9505f) / 1.08883f;
            float fx = F(x), fy = F(y), fz = F(z);
            return (116f * fy - 16f, 500f * (fx - fy), 200f * (fy - fz));
        }

        private static float F(float t) => t > .008856f ? MathF.Cbrt(t) : 7.787f * t + 16f / 116f;
        private static float ToLinear(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f);
        private static byte ToByte(float linear)
        {
            float c = Math.Clamp(linear, 0f, 1f);
            float s = c <= .0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - .055f;
            return (byte)Math.Clamp((int)MathF.Round(s * 255f), 0, 255);
        }
    }
}
