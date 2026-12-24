using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dialogue.Data;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dialogue.Presentation
{
    /// <summary>
    /// Draws wrapped <see cref="RichText"/> glyph by glyph through UIFonts (sharp at any resolution): shake, wave, erased
    /// gaps, named colors, and only the first <c>shown</c> glyphs (typewriter). Callers pass the layout from
    /// <see cref="RichTextLayout.Wrap"/> measured with the same font and scale.
    /// </summary>
    public static class RichTextDrawer
    {
        public static void Draw(SpriteBatch batch, SpriteFont font, RichText text, IReadOnlyList<PlacedGlyph> layout, int shown,
            Vector2 origin, float scale, float lineHeight, Color baseColor, Func<string, Color?> colorOf, float time,
            Texture2D pixel = null, Color? shadow = null)
        {
            foreach (var pg in layout)
            {
                if (pg.Index >= shown) continue;
                var g = text.Glyphs[pg.Index];
                if (g.IsSpace) continue;
                var pos = origin + new Vector2(pg.X, pg.Line * lineHeight);
                if ((g.Effect & GlyphEffect.Shake) != 0)
                {
                    int tick = (int)(time * 30f);
                    pos += new Vector2(Noise(pg.Index, tick, 1) * 2f - 1f, Noise(pg.Index, tick, 2) * 2f - 1f) * 1.6f * scale;
                }
                if ((g.Effect & GlyphEffect.Wave) != 0) pos.Y += MathF.Sin(time * 6f + pg.Index * 0.55f) * 2.5f * scale;
                pos = new Vector2(MathF.Round(pos.X), MathF.Round(pos.Y));
                Color color = (g.Color != null ? colorOf?.Invoke(g.Color) : null) ?? baseColor;
                string s = g.Char.ToString();
                if ((g.Effect & GlyphEffect.Erased) != 0)
                {
                    // A forgotten word: a faint smudge where the letter was.
                    var size = UIFonts.Measure(font, s, scale);
                    if (pixel != null) batch.Draw(pixel, new Rectangle((int)pos.X, (int)(pos.Y + size.Y * 0.45f), Math.Max(1, (int)size.X), Math.Max(2, (int)(size.Y * 0.18f))), color * 0.28f);
                    UIFonts.DrawString(batch, font, s, pos, color * 0.10f, scale);
                    continue;
                }
                if (shadow.HasValue) UIFonts.DrawString(batch, font, s, pos + new Vector2(2, 2), shadow.Value, scale);
                UIFonts.DrawString(batch, font, s, pos, color, scale);
            }
        }

        private static float Noise(int i, int tick, int salt)
        {
            unchecked
            {
                uint h = (uint)(i * 73856093) ^ (uint)(tick * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
