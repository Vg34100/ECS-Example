using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Camera.Components;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class SummitVictorySystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private SpriteFont _font;
        private bool _victoryTriggered = false;
        private float _bannerAlpha = 0f;

        public SummitVictorySystem(GraphicsDevice graphicsDevice, SpriteFont font = null)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Update(World world, float deltaTime)
        {
            // Check player proximity to Hawk Peak Summit Flag at (520, -1645)
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pos))
                    continue;

                if (pos.Value.Y <= -1580f)
                {
                    _victoryTriggered = true;
                    _bannerAlpha = MathHelper.Clamp(_bannerAlpha + deltaTime * 1.5f, 0f, 1f);

                    // Zoom camera out for panoramic summit view
                    foreach (var camEntity in world.Query<CameraComponent>())
                    {
                        if (world.TryGetComponent<CameraComponent>(camEntity, out var cam))
                        {
                            cam.Zoom = MathHelper.Lerp(cam.Zoom, 0.75f, deltaTime * 2f);
                            world.AddComponent(camEntity, cam);
                        }
                    }
                    break;
                }
            }
        }

        public void Draw(World world)
        {
            if (!_victoryTriggered) return;

            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            int bannerWidth = (int)(screenSize.X * 0.75f);
            int bannerHeight = 110;
            int bannerX = (int)((screenSize.X - bannerWidth) * 0.5f);
            int bannerY = 80;

            Rectangle bannerRect = new Rectangle(bannerX, bannerY, bannerWidth, bannerHeight);

            Color bgCol = new Color(15, 20, 35, (int)(220 * _bannerAlpha));
            Color borderCol = new Color(255, 215, 0, (int)(255 * _bannerAlpha));

            _spriteBatch.Draw(_pixel, bannerRect, bgCol);
            DrawOutline(bannerRect, borderCol, 3);

            if (_font != null)
            {
                string title = "★ HAWK PEAK SUMMIT REACHED! ★";
                Vector2 titleSize = _font.MeasureString(title) * 1.0f;
                _spriteBatch.DrawString(_font, title, new Vector2((screenSize.X - titleSize.X) * 0.5f, bannerY + 16), borderCol * _bannerAlpha, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);

                string subtitle = "You have scaled the highest peak in the mountain realm!";
                Vector2 subSize = _font.MeasureString(subtitle) * 0.75f;
                _spriteBatch.DrawString(_font, subtitle, new Vector2((screenSize.X - subSize.X) * 0.5f, bannerY + 60), Color.White * _bannerAlpha, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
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
