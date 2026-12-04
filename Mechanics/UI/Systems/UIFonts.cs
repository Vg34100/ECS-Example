using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Draws text with the font size closest to how big it really ends up on screen (UI scale x native
    /// resolution), so text is never a small font blown up (blurry) or a huge one squeezed down (shimmery).
    /// Layout still measures with the base font; the larger sizes are the same face, so widths match.
    /// </summary>
    public static class UIFonts
    {
        private static readonly List<SpriteFont> _larger = new List<SpriteFont>();

        /// <summary>Larger copies of the default font, any order (loaded by Game1; may be empty).</summary>
        public static void SetLargerSizes(IEnumerable<SpriteFont> fonts)
        {
            _larger.Clear();
            foreach (var font in fonts) if (font != null) _larger.Add(font);
            _larger.Sort((a, b) => a.LineSpacing.CompareTo(b.LineSpacing));
        }

        /// <summary>Font and scale to draw <paramref name="font"/> text at <paramref name="scale"/>.</summary>
        public static (SpriteFont font, float scale) Pick(SpriteFont font, float scale)
        {
            if (font == null || font.LineSpacing <= 0 || _larger.Count == 0) return (font, scale);
            // Glyph height wanted in output pixels: use the smallest font that needs at most 15% enlargement
            // (the steps 14/24/40/64 keep the shrink of the chosen font above ~0.6, where bilinear stays clean).
            float wanted = scale * RenderResolution.Scale * font.LineSpacing;
            if (wanted <= font.LineSpacing * 1.15f) return (font, scale);
            foreach (var larger in _larger)
            {
                if (larger.LineSpacing * 1.15f >= wanted || larger == _larger[_larger.Count - 1])
                    return (larger, scale * font.LineSpacing / larger.LineSpacing);
            }
            return (font, scale);
        }

        public static Vector2 Measure(SpriteFont font, string text, float scale)
        {
            var (drawFont, drawScale) = Pick(font, scale);
            return drawFont.MeasureString(text) * drawScale;
        }

        public static void DrawString(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, Color color, float scale)
        {
            var (drawFont, drawScale) = Pick(font, scale);
            spriteBatch.DrawString(drawFont, text, position, color, 0f, Vector2.Zero, drawScale, SpriteEffects.None, 0f);
        }
    }
}
