using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Linq;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Renders clean rounded health pips for health.
    /// </summary>
    public class UIHeartsSystem
    {
        private readonly Texture2D _pixel;
        private readonly Texture2D _pip;

        public UIHeartsSystem(GraphicsDevice graphicsDevice)
        {
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            _pip = ECS_Base.Mechanics.Rendering.DeviceTextureCache.Get(graphicsDevice, "ui-hearts-pip", CreateRoundedPip);
        }

        public void Draw(World world, SpriteBatch spriteBatch, SpriteFont font = null)
        {
            foreach (var entity in world.Query<UIHeartsComponent>())
            {
                if (!world.TryGetComponent<UIHeartsComponent>(entity, out var hearts))
                    continue;
                if (!hearts.Visible)
                    continue;

                if (!TryGetStats(world, hearts.TargetEntityId, out var stats))
                    continue;

                if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(hearts.Position));
                DrawHearts(spriteBatch, hearts, stats, font);
            }
            if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawHearts(SpriteBatch spriteBatch, UIHeartsComponent hearts, StatsComponent stats, SpriteFont font)
        {
            int unitsPerHeart = hearts.UnitsPerHeart <= 0 ? 2 : hearts.UnitsPerHeart;
            var layout = UIHealthPipLayout.Compute(hearts, stats.MaxHealth);
            if (layout.Form == UIHealthReadoutForm.Bar)
            {
                DrawBar(spriteBatch, layout, hearts, stats, unitsPerHeart, font);
                return;
            }
            for (int i = 0; i < layout.Pips; i++)
            {
                float heartValue = stats.Health - (i * unitsPerHeart);
                float fillPercent = MathHelper.Clamp(heartValue / unitsPerHeart, 0f, 1f);
                DrawPip(spriteBatch, layout.Pip(i), hearts, fillPercent);
            }
        }

        /// <summary>Bar form: outline, empty track, fill, a tick every five pips, and the health as a number after it.</summary>
        private void DrawBar(SpriteBatch spriteBatch, UIHealthPipLayout layout, UIHeartsComponent hearts, StatsComponent stats, int unitsPerHeart, SpriteFont font)
        {
            var bar = layout.Bar;
            if (hearts.OutlineColor.A > 0)
                spriteBatch.Draw(_pixel, new Rectangle(bar.X - 2, bar.Y - 2, bar.Width + 4, bar.Height + 4), hearts.OutlineColor);
            spriteBatch.Draw(_pixel, bar, hearts.EmptyColor);
            float fraction = stats.MaxHealth > 0f ? MathHelper.Clamp(stats.Health / stats.MaxHealth, 0f, 1f) : 0f;
            int fill = (int)System.MathF.Round(bar.Width * fraction);
            if (fill > 0) spriteBatch.Draw(_pixel, new Rectangle(bar.X, bar.Y, fill, bar.Height), hearts.FillColor);
            float tickUnits = unitsPerHeart * 5f;
            for (float units = tickUnits; units < stats.MaxHealth - .01f; units += tickUnits)
            {
                int x = bar.X + (int)System.MathF.Round(bar.Width * units / stats.MaxHealth);
                spriteBatch.Draw(_pixel, new Rectangle(x - 1, bar.Y, 2, bar.Height), hearts.OutlineColor);
            }
            if (font == null) return;
            float health = System.MathF.Max(0f, stats.Health);
            string text = System.MathF.Abs(health - System.MathF.Round(health)) < .05f ? ((int)System.MathF.Round(health)).ToString() : health.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            const float scale = .9f;
            var size = UIFonts.Measure(font, text, scale);
            UIFonts.DrawString(spriteBatch, font, text, new Vector2(bar.Right + 8, bar.Y + (bar.Height - size.Y) / 2f), hearts.TextColor, scale);
        }

        private void DrawPip(SpriteBatch spriteBatch, Rectangle destination, UIHeartsComponent hearts, float fillPercent)
        {
            int size = destination.Width;
            if (hearts.OutlineColor.A > 0)
                spriteBatch.Draw(_pip, new Rectangle(destination.X - 2, destination.Y - 2, size + 4, size + 4), hearts.OutlineColor);
            spriteBatch.Draw(_pip, destination, hearts.EmptyColor);
            int fillWidth = (int)System.MathF.Round(size * fillPercent);
            if (fillWidth > 0)
                spriteBatch.Draw(_pip, new Rectangle(destination.X, destination.Y, fillWidth, size), new Rectangle(0, 0, (int)(_pip.Width * fillPercent), _pip.Height), hearts.FillColor);
        }

        private static Texture2D CreateRoundedPip(GraphicsDevice graphicsDevice)
        {
            const int size = 64;
            var texture = new Texture2D(graphicsDevice, size, size);
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int coverage = 0;
                    for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float px = ((x + (sx + .5f) / 2f) / size) * 2f - 1f;
                        float py = ((y + (sy + .5f) / 2f) / size) * 2f - 1f;
                        if (InsideRoundedPip(px, py)) coverage++;
                    }
                    byte alpha = (byte)(coverage * 63);
                    // SpriteBatch's default blend is premultiplied. Transparent texels must have
                    // zero RGB too, otherwise the texture becomes a faint square backdrop.
                    data[y * size + x] = new Color(alpha, alpha, alpha, alpha);
                }
            }
            texture.SetData(data);
            return texture;
        }

        private static bool InsideRoundedPip(float x, float y)
        {
            const float halfExtent = .84f;
            const float cornerRadius = .31f;
            float dx = System.MathF.Max(System.MathF.Abs(x) - (halfExtent - cornerRadius), 0f);
            float dy = System.MathF.Max(System.MathF.Abs(y) - (halfExtent - cornerRadius), 0f);
            return dx * dx + dy * dy <= cornerRadius * cornerRadius;
        }

        private bool TryGetStats(World world, int entityId, out StatsComponent stats)
        {
            stats = default;
            var target = world.GetEntities().FirstOrDefault(e => e.Id == entityId);
            if (target == null)
                return false;

            return world.TryGetComponent(target, out stats);
        }
    }
}
