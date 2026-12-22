using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>Programmer-art primitives on one white pixel: rectangles, outlines, discs, rings, lines.</summary>
    public sealed class TdPaint
    {
        public readonly SpriteBatch Batch;
        public Texture2D Pixel;

        public TdPaint(SpriteBatch batch, Texture2D pixel) { Batch = batch; Pixel = pixel; }

        public void Rect(float x, float y, float w, float h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Batch.Draw(Pixel, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);
        }

        public void Rect(Rectangle r, Color c) => Rect(r.X, r.Y, r.Width, r.Height, c);

        public void Outline(float x, float y, float w, float h, Color c, float t = 1f)
        {
            Rect(x, y, w, t, c); Rect(x, y + h - t, w, t, c);
            Rect(x, y + t, t, h - 2 * t, c); Rect(x + w - t, y + t, t, h - 2 * t, c);
        }

        /// <summary>Filled disc made of horizontal spans (whole pixels at world scale: reads as pixel art).</summary>
        public void Disc(Vector2 center, float radius, Color c)
        {
            if (radius <= 0.3f) return;
            int r = (int)MathF.Ceiling(radius);
            for (int dy = -r; dy <= r; dy++)
            {
                float yy = dy + 0.5f;
                float half = MathF.Sqrt(MathF.Max(0f, radius * radius - yy * yy));
                if (half <= 0.2f) continue;
                Rect(MathF.Round(center.X - half), MathF.Round(center.Y + dy), MathF.Round(half * 2f), 1f, c);
            }
        }

        /// <summary>Ellipse (wider than tall, for shadows).</summary>
        public void Ellipse(Vector2 center, float rx, float ry, Color c)
        {
            if (rx <= 0.3f || ry <= 0.3f) return;
            int r = (int)MathF.Ceiling(ry);
            for (int dy = -r; dy <= r; dy++)
            {
                float yy = (dy + 0.5f) / ry;
                float half = rx * MathF.Sqrt(MathF.Max(0f, 1f - yy * yy));
                if (half <= 0.2f) continue;
                Rect(MathF.Round(center.X - half), MathF.Round(center.Y + dy), MathF.Round(half * 2f), 1f, c);
            }
        }

        public void Ring(Vector2 center, float radius, Color c, float thickness = 1f, int segments = 32)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathHelper.TwoPi / segments, a1 = (i + 1) * MathHelper.TwoPi / segments;
                Line(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, c, thickness);
            }
        }

        public void Line(Vector2 a, Vector2 b, Color c, float thickness = 1f)
        {
            Vector2 d = b - a;
            float length = d.Length();
            if (length < 0.01f) return;
            float angle = MathF.Atan2(d.Y, d.X);
            Batch.Draw(Pixel, a, null, c, angle, new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        /// <summary>Diamond (gems, glints).</summary>
        public void Diamond(Vector2 center, float rx, float ry, Color c)
        {
            int h = (int)MathF.Ceiling(ry);
            for (int dy = -h; dy < h; dy++)
            {
                float t = 1f - MathF.Abs(dy + 0.5f) / ry;
                float half = MathF.Max(0.5f, rx * t);
                Rect(MathF.Round(center.X - half), MathF.Round(center.Y + dy), MathF.Max(1f, MathF.Round(half * 2f)), 1f, c);
            }
        }

        /// <summary>Heart shape about 7x6 scaled by <paramref name="s"/>. <paramref name="fill"/> 0..1 fills left to right in halves.</summary>
        public void Heart(Vector2 topLeft, float s, Color full, Color empty, float fill = 1f)
        {
            // rows of a 7x6 heart mask
            string[] rows = { ".##.##.", "#######", "#######", ".#####.", "..###..", "...#..." };
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < 7; x++)
                {
                    if (rows[y][x] != '#') continue;
                    bool filled = (x + 0.5f) / 7f <= fill + 0.001f;
                    Rect(topLeft.X + x * s, topLeft.Y + y * s, s, s, filled ? full : empty);
                }
        }

        public static Color Shade(Color c, float f) => new Color((int)Math.Clamp(c.R * f, 0, 255), (int)Math.Clamp(c.G * f, 0, 255), (int)Math.Clamp(c.B * f, 0, 255), c.A);

        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, MathHelper.Clamp(t, 0f, 1f));

        /// <summary>Stable 0..1 noise per tile (for speckles that do not flicker).</summary>
        public static float Hash(int x, int y, int salt = 0)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
