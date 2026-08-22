using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Rendering.Systems
{
    public class ParallaxBackgroundSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;

        public ParallaxBackgroundSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            if (_cameraSystem == null) return;

            Vector2 camPos = Vector2.Zero;
            foreach (var entity in world.Query<CameraComponent>())
            {
                if (world.TryGetComponent<CameraComponent>(entity, out var cam) && cam.IsActive)
                {
                    camPos = cam.Position;
                    break;
                }
            }

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            // Draw multi-layered distant mountain silhouettes
            DrawMountainRange(camPos, scrollFactor: 0.18f, baseColor: new Color(18, 25, 42), heightOffset: 120);
            DrawMountainRange(camPos, scrollFactor: 0.42f, baseColor: new Color(28, 38, 62), heightOffset: 240);

            _spriteBatch.End();
        }

        private void DrawMountainRange(Vector2 camPos, float scrollFactor, Color baseColor, int heightOffset)
        {
            int viewWidth = _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280;
            int viewHeight = _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720;

            float offsetX = -(camPos.X * scrollFactor) % viewWidth;
            if (offsetX > 0) offsetX -= viewWidth;

            Rectangle bgRect = new Rectangle((int)offsetX, viewHeight - heightOffset, viewWidth * 2, heightOffset);
            _spriteBatch.Draw(_pixel, bgRect, baseColor);
        }
    }
}
