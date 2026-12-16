using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class SummitVictorySystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
        }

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
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Update(World world, float deltaTime)
        {
            // Check player landing directly on Hawk Peak Summit Platform at X: 380-820, Y: -1600
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pos))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(playerEntity, out var phys)) isGrounded = phys.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(playerEntity, out var gComp)) isGrounded = gComp.IsGrounded;

                // Require player to actually touch/land directly on the Hawk Peak Summit platform!
                bool isOnSummitPlatform = isGrounded &&
                                          pos.Value.X >= 380f && pos.Value.X <= 820f &&
                                          pos.Value.Y >= -1650f && pos.Value.Y <= -1560f;

                if (isOnSummitPlatform)
                {
                    _victoryTriggered = true;
                    _bannerAlpha = MathHelper.Clamp(_bannerAlpha + deltaTime * 1.5f, 0f, 1f);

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

            _spriteBatch.Begin(blendState: BlendState.AlphaBlend);

            // Semi-translucent top victory banner
            int bannerH = 110;
            Rectangle bannerRect = new Rectangle(0, 0, (int)screenSize.X, bannerH);
            _spriteBatch.Draw(_pixel, bannerRect, new Color(15, 25, 45, 210) * _bannerAlpha);

            if (_font != null)
            {
                string title = "HAWK PEAK SUMMIT REACHED!";
                string sub = "Congratulations! You have conquered the mountain realm!";
                Vector2 tSize = _font.MeasureString(title);
                Vector2 sSize = _font.MeasureString(sub) * 0.70f;

                _spriteBatch.DrawString(_font, title, new Vector2((screenSize.X - tSize.X) / 2f, 22), new Color(255, 215, 0) * _bannerAlpha);
                _spriteBatch.DrawString(_font, sub, new Vector2((screenSize.X - sSize.X) / 2f, 62), new Color(200, 235, 255) * _bannerAlpha, 0f, Vector2.Zero, 0.70f, SpriteEffects.None, 0f);
            }

            _spriteBatch.End();
        }
    }
}
