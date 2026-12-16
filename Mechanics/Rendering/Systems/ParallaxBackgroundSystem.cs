using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Rendering.Systems
{
    public class ParallaxBackgroundSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own SpriteBatch (the white pixel is shared).</summary>
        public void Dispose() => _spriteBatch?.Dispose();

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;

        public ParallaxBackgroundSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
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

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: RenderResolution.Matrix);

            // Layer 1: Distant Deep Blue Mountain Peaks (0.15x parallax)
            DrawVectorMountainPeaks(camPos, scrollFactor: 0.15f, color: new Color(22, 32, 54), peakHeight: 280, peakSpacing: 220);

            // Layer 2: Mid-distance Indigo Mountain Peaks (0.35x parallax)
            DrawVectorMountainPeaks(camPos, scrollFactor: 0.35f, color: new Color(34, 48, 76), peakHeight: 200, peakSpacing: 160);

            _spriteBatch.End();
        }

        private void DrawVectorMountainPeaks(Vector2 camPos, float scrollFactor, Color color, int peakHeight, int peakSpacing)
        {
            var view = RenderResolution.VirtualViewport(_graphicsDevice);
            int viewWidth = view.X > 0 ? view.X : 1280;
            int viewHeight = view.Y > 0 ? view.Y : 720;

            float offsetX = -(camPos.X * scrollFactor) % peakSpacing;
            if (offsetX > 0) offsetX -= peakSpacing;

            for (float x = offsetX - peakSpacing; x < viewWidth + peakSpacing * 2; x += peakSpacing)
            {
                Vector2 peak = new Vector2(x + peakSpacing * 0.5f, viewHeight - peakHeight);
                Vector2 leftBase = new Vector2(x, viewHeight);
                Vector2 rightBase = new Vector2(x + peakSpacing, viewHeight);

                // Draw peak outline linework
                DrawLine(leftBase, peak, color, 3);
                DrawLine(peak, rightBase, color, 3);

                // Fill base rectangle under peak
                Rectangle baseFill = new Rectangle((int)x, viewHeight - peakHeight / 2, peakSpacing, peakHeight / 2);
                _spriteBatch.Draw(_pixel, baseFill, color * 0.85f);
            }
        }

        private void DrawLine(Vector2 point1, Vector2 point2, Color color, float thickness)
        {
            float distance = Vector2.Distance(point1, point2);
            float angle = MathF.Atan2(point2.Y - point1.Y, point2.X - point1.X);

            _spriteBatch.Draw(
                _pixel,
                point1,
                null,
                color,
                angle,
                Vector2.Zero,
                new Vector2(distance, thickness),
                SpriteEffects.None,
                0f
            );
        }
    }
}
