using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private SpriteFont _font;
        private float _flashTimer = 0f;

        public HikePresentationSystem(GraphicsDevice graphicsDevice, SpriteFont font = null)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Draw(World world)
        {
            _flashTimer += 0.016f;
            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            // 1. Draw Golden Feather Stamina HUD (Top-Left)
            foreach (var entity in world.Query<StaminaComponent>())
            {
                if (!world.TryGetComponent<StaminaComponent>(entity, out var stamina))
                    continue;

                int startX = 24;
                int startY = 24;
                int featherWidth = 18;
                int featherHeight = 28;
                int spacing = 10;

                bool isLowStamina = stamina.CurrentStamina < 0.25f;
                Color fillColor = isLowStamina && (System.MathF.Sin(_flashTimer * 16f) > 0f) ? new Color(255, 60, 70) : new Color(255, 215, 0);

                if (_font != null)
                {
                    _spriteBatch.DrawString(_font, "GOLDEN FEATHERS", new Vector2(startX, startY - 18), new Color(255, 230, 140), 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
                }

                for (int i = 0; i < stamina.SegmentCount; i++)
                {
                    float segmentStart = i * stamina.StaminaPerSegment;
                    float fillRatio = MathHelper.Clamp((stamina.CurrentStamina - segmentStart) / stamina.StaminaPerSegment, 0f, 1f);

                    Rectangle featherRect = new Rectangle(startX + i * (featherWidth + spacing), startY + 8, featherWidth, featherHeight);

                    // Socket background
                    _spriteBatch.Draw(_pixel, featherRect, new Color(35, 42, 55, 200));
                    DrawOutline(featherRect, new Color(180, 190, 210), 2);

                    // Fill ratio
                    if (fillRatio > 0f)
                    {
                        int fillHeight = (int)(featherHeight * fillRatio);
                        Rectangle fillRect = new Rectangle(featherRect.X + 2, featherRect.Bottom - fillHeight - 2, featherWidth - 4, fillHeight);
                        _spriteBatch.Draw(_pixel, fillRect, fillColor);
                    }
                }
                break;
            }

            // 2. Draw Vector Controls Overlay (Top-Right)
            if (_font != null)
            {
                string infoText = "CONTROLS:\n[A/D or Arrows] Move\n[SPACE] Jump / Hold GLIDE\n[W/UP at Wall] CLIMB\n[SHIFT] Air-Dash\n[S/DOWN] Slope Surf\n[E] Tether Slingshot / Talk\n[Q] Sonar Echo Pulse";
                Vector2 infoSize = _font.MeasureString(infoText) * 0.62f;
                _spriteBatch.DrawString(_font, infoText, new Vector2(screenSize.X - infoSize.X - 24, 24), new Color(180, 210, 245), 0f, Vector2.Zero, 0.62f, SpriteEffects.None, 0f);
            }

            _spriteBatch.End();
        }

        private void DrawOutline(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
        }
    }
}
