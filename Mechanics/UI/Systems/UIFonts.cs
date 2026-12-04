using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Picks a sharper font when text ends up drawn larger than the base font's own pixels
    /// (native-resolution rendering on a big screen, or big titles). Layout still measures the base font.
    /// </summary>
    public static class UIFonts
    {
        /// <summary>The same face as the default font at a larger point size (loaded by Game1, may be null).</summary>
        public static SpriteFont HighResolution { get; set; }

        /// <summary>Font and scale to draw <paramref name="font"/> text at <paramref name="scale"/>.</summary>
        public static (SpriteFont font, float scale) Pick(SpriteFont font, float scale)
        {
            var high = HighResolution;
            if (high == null || font == null || high == font || font.LineSpacing <= 0) return (font, scale);
            float highScale = scale * font.LineSpacing / high.LineSpacing;
            // Use the big font only when it is not shrunk much (bilinear minification below ~0.6 shimmers).
            if (scale * RenderResolution.Scale <= 1.05f || highScale * RenderResolution.Scale < .6f) return (font, scale);
            return (high, highScale);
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
