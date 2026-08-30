using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Linq;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Renders hearts for health.
    /// </summary>
    public class UIHeartsSystem
    {
        private readonly Texture2D _pixel;
        private readonly Texture2D _heart;

        public UIHeartsSystem(GraphicsDevice graphicsDevice)
        {
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _heart = CreateSmoothHeart(graphicsDevice);
        }

        public void Draw(World world, SpriteBatch spriteBatch)
        {
            foreach (var entity in world.Query<UIHeartsComponent>())
            {
                if (!world.TryGetComponent<UIHeartsComponent>(entity, out var hearts))
                    continue;
                if (!hearts.Visible)
                    continue;

                if (!TryGetStats(world, hearts.TargetEntityId, out var stats))
                    continue;

                DrawHearts(spriteBatch, hearts, stats);
            }
        }

        private void DrawHearts(SpriteBatch spriteBatch, UIHeartsComponent hearts, StatsComponent stats)
        {
            int unitsPerHeart = hearts.UnitsPerHeart <= 0 ? 2 : hearts.UnitsPerHeart;
            int maxHearts = (int)System.Math.Ceiling(stats.MaxHealth / unitsPerHeart);

            for (int i = 0; i < maxHearts; i++)
            {
                float heartValue = stats.Health - (i * unitsPerHeart);
                float fillPercent = MathHelper.Clamp(heartValue / unitsPerHeart, 0f, 1f);

                Vector2 heartPos = new Vector2(
                    hearts.Position.X + i * (hearts.HeartSize + hearts.HeartSpacing),
                    hearts.Position.Y
                );

                DrawHeart(spriteBatch, heartPos, hearts, fillPercent);
            }
        }

        private void DrawHeart(SpriteBatch spriteBatch, Vector2 pos, UIHeartsComponent hearts, float fillPercent)
        {
            int size = hearts.HeartSize;
            var destination = new Rectangle((int)pos.X, (int)pos.Y, size, size);
            if (hearts.OutlineColor.A > 0)
                spriteBatch.Draw(_heart, new Rectangle(destination.X - 2, destination.Y - 2, size + 4, size + 4), hearts.OutlineColor);
            spriteBatch.Draw(_heart, destination, hearts.EmptyColor);
            int fillWidth = (int)System.MathF.Round(size * fillPercent);
            if (fillWidth > 0)
                spriteBatch.Draw(_heart, new Rectangle(destination.X, destination.Y, fillWidth, size), new Rectangle(0, 0, (int)(_heart.Width * fillPercent), _heart.Height), hearts.FillColor);
        }

        private static Texture2D CreateSmoothHeart(GraphicsDevice graphicsDevice)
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
                        float px = ((x + (sx + .5f) / 2f) / size) * 2.25f - 1.125f;
                        float py = ((y + (sy + .5f) / 2f) / size) * 2.15f - .88f;
                        if (InsideHeart(px, py)) coverage++;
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

        private static bool InsideHeart(float x, float y)
        {
            // Two round lobes plus a clean lower chevron: intentionally less mathematical
            // than the old implicit equation, so the top reads as a true heart at HUD scale.
            bool leftLobe = (x + .31f) * (x + .31f) + (y + .24f) * (y + .24f) <= .49f * .49f;
            bool rightLobe = (x - .31f) * (x - .31f) + (y + .24f) * (y + .24f) <= .49f * .49f;
            if (leftLobe || rightLobe) return true;
            if (y < -.15f || y > 1.02f) return false;
            float halfWidth = .74f * (1.02f - y) / 1.17f;
            return System.MathF.Abs(x) <= halfWidth;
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
