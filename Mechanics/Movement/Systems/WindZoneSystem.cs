using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class WindZoneSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own SpriteBatch (the white pixel is shared).</summary>
        public void Dispose() => _spriteBatch?.Dispose();

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private float _animTimer = 0f;

        public WindZoneSystem(GraphicsDevice graphicsDevice = null, CameraSystem cameraSystem = null)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice != null)
            {
                _spriteBatch = new SpriteBatch(graphicsDevice);
                _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            }
        }

        public void Update(World world, float deltaTime)
        {
            _animTimer += deltaTime;

            foreach (var zoneEntity in world.Query<WindZoneComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos) ||
                    !world.TryGetComponent<WindZoneComponent>(zoneEntity, out var zone))
                    continue;

                Rectangle zoneBounds = new Rectangle(
                    (int)zonePos.Value.X + zone.ZoneArea.X,
                    (int)zonePos.Value.Y + zone.ZoneArea.Y,
                    zone.ZoneArea.Width,
                    zone.ZoneArea.Height
                );

                foreach (var actorEntity in world.Query<VelocityComponent, PositionComponent>())
                {
                    if (actorEntity.Id == zoneEntity.Id) continue;
                    if (!world.TryGetComponent<PositionComponent>(actorEntity, out var actorPos) ||
                        !world.TryGetComponent<VelocityComponent>(actorEntity, out var actorVel))
                        continue;

                    if (zoneBounds.Contains((int)actorPos.Value.X, (int)actorPos.Value.Y))
                    {
                        // Gliding boosts wind force significantly
                        float multiplier = 1.0f;
                        if (world.TryGetComponent<GlidingComponent>(actorEntity, out var glide) && glide.IsGliding)
                        {
                            multiplier = 1.8f;
                        }

                        actorVel.Value += zone.ForceVector * multiplier * deltaTime;
                        world.AddComponent(actorEntity, actorVel);
                    }
                }
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || _pixel == null) return;

            Matrix transform = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;
            _spriteBatch.Begin(transformMatrix: transform, samplerState: SamplerState.PointClamp);

            foreach (var zoneEntity in world.Query<WindZoneComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos) ||
                    !world.TryGetComponent<WindZoneComponent>(zoneEntity, out var zone))
                    continue;

                Rectangle bounds = new Rectangle(
                    (int)zonePos.Value.X + zone.ZoneArea.X,
                    (int)zonePos.Value.Y + zone.ZoneArea.Y,
                    zone.ZoneArea.Width,
                    zone.ZoneArea.Height
                );

                // Draw translucent cyan wind shaft background container
                _spriteBatch.Draw(_pixel, bounds, new Color(100, 220, 255, 30));
                DrawOutline(bounds, new Color(100, 220, 255, 120), 2);

                // Draw rising animated vector wind currents
                int streamLines = bounds.Width / 24;
                for (int i = 0; i < streamLines; i++)
                {
                    float xPos = bounds.X + 12 + i * 24;
                    float offsetY = ((_animTimer * 220f + i * 45f) % bounds.Height);
                    float yPos = bounds.Bottom - offsetY;

                    Rectangle lineRect = new Rectangle((int)xPos, (int)yPos, 2, 24);
                    Color windCol = new Color(150, 235, 255, 190);
                    _spriteBatch.Draw(_pixel, lineRect, windCol);
                }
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
