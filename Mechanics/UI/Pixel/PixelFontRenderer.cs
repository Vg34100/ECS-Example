using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Pixel
{
    /// <summary>
    /// Draws a <see cref="PixelFace"/> as solid runs of the shared white pixel (one quad per horizontal run of ink), so
    /// glyphs stay crisp whatever sampler the batch uses. Positions snap to whole target pixels and every font pixel is a
    /// whole number of target pixels.
    /// </summary>
    public static class PixelFontRenderer
    {
        /// <summary>Horizontal ink runs of one glyph: x, y, length in font pixels (relative to the glyph's trimmed left).</summary>
        public static IReadOnlyList<(int x, int y, int length)> Runs(PixelFace face, char c)
        {
            lock (Gate)
            {
                var key = (face, face.Normalize(c));
                if (Cache.TryGetValue(key, out var runs)) return runs;
                runs = new List<(int, int, int)>();
                if (face.TryGet(c, out var g))
                    for (int y = 0; y < g.Rows.Length; y++)
                    {
                        var row = g.Rows[y];
                        int x = g.Left, end = g.Left + g.Width;
                        while (x < end)
                        {
                            if (x >= row.Length || row[x] != '#') { x++; continue; }
                            int start = x;
                            while (x < end && x < row.Length && row[x] == '#') x++;
                            runs.Add((start - g.Left, y, x - start));
                        }
                    }
                Cache[key] = runs;
                return runs;
            }
        }

        private static readonly Dictionary<(PixelFace, char), List<(int, int, int)>> Cache = new Dictionary<(PixelFace, char), List<(int, int, int)>>();
        private static readonly object Gate = new object();

        /// <summary>
        /// Draws <paramref name="text"/> with its top-left at <paramref name="position"/> (batch space, usually virtual
        /// pixels). <paramref name="targetPixelsPerFontPixel"/> is a whole number of target pixels; <paramref name="batchToTarget"/>
        /// is the batch's scale to the render target (RenderResolution.Scale for UI batches).
        /// </summary>
        public static void Draw(SpriteBatch batch, PixelFace face, string text, Vector2 position, Color color, int targetPixelsPerFontPixel, float batchToTarget)
        {
            if (string.IsNullOrEmpty(text) || batch == null || face == null) return;
            var white = WhitePixel.For(batch.GraphicsDevice);
            float s = batchToTarget > 0f ? batchToTarget : 1f;
            int n = Math.Max(1, targetPixelsPerFontPixel);
            float startX = MathF.Round(position.X * s), y = MathF.Round(position.Y * s) + face.PadTop * n;
            float x = startX;
            foreach (char raw in text)
            {
                if (raw == '\n') { x = startX; y += face.LineHeight * n; continue; }
                if (raw != ' ')
                    foreach (var (rx, ry, length) in Runs(face, raw))
                        batch.Draw(white, new Vector2((x + rx * n) / s, (y + ry * n) / s), null, color, 0f, Vector2.Zero,
                            new Vector2(length * n / s, n / s), SpriteEffects.None, 0f);
                x += face.Advance(raw) * n;
            }
        }
    }
}
