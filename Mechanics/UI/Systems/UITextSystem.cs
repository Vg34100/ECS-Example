using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Renders UI text in screen space
    /// </summary>
    public class UITextSystem
    {
        public void Draw(World world, SpriteBatch spriteBatch)
        {
            foreach (var entity in world.Query<UITextComponent>())
            {
                if (!world.TryGetComponent<UITextComponent>(entity, out var text))
                    continue;

                if (text.Font == null || string.IsNullOrEmpty(text.Text))
                    continue;

                if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(text.Position));
                Vector2 position = text.Position;

                // Apply alignment
                if (text.Alignment != TextAlignment.Left)
                {
                    Vector2 textSize = text.Font.MeasureString(text.Text);

                    if (text.Alignment == TextAlignment.Center)
                    {
                        position.X -= (textSize.X * text.Scale) / 2f;
                    }
                    else if (text.Alignment == TextAlignment.Right)
                    {
                        position.X -= textSize.X * text.Scale;
                    }
                }

                // Sharper font when the text is drawn big (native resolution); origin is in font pixels, so rescale it.
                var (drawFont, drawScale) = UIFonts.Pick(text.Font, text.Scale);
                Vector2 origin = drawScale > 0f ? text.Origin * (text.Scale / drawScale) : text.Origin;
                spriteBatch.DrawString(
                    drawFont,
                    text.Text,
                    position,
                    text.Color,
                    text.Rotation,
                    origin,
                    drawScale,
                    SpriteEffects.None,
                    text.LayerDepth
                );
            }
            if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }
    }
}
