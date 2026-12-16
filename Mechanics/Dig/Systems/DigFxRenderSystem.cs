using System;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Draws Dig's feel particles in world space (over the darkness, under the HUD): chunks, sparks, dashed rings, dust.</summary>
    public class DigFxRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
        }

        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;

        public DigFxRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Draw(World world)
        {
            bool any = false;
            foreach (var _ in world.Query<DigFxParticleComponent>()) { any = true; break; }
            if (!any) return;

            _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
            foreach (var entity in world.Query<DigFxParticleComponent>())
            {
                var p = world.GetComponent<DigFxParticleComponent>(entity);
                float t = p.T;
                float size = MathHelper.Lerp(p.StartSize, p.EndSize, t);
                Color color = Color.Lerp(p.StartColor, p.EndColor, t);
                switch (p.Kind)
                {
                    case DigFxKind.Debris:
                    case DigFxKind.Dust:
                        _batch.Draw(_pixel, p.Position, null, color, p.Kind == DigFxKind.Debris ? p.Rotation : 0f, new Vector2(0.5f, 0.5f), size, SpriteEffects.None, 0f);
                        break;
                    case DigFxKind.Spark:
                    {
                        float speed = p.Velocity.Length();
                        float length = MathHelper.Clamp(speed * 0.025f, 1f, 4.5f);
                        float angle = MathF.Atan2(p.Velocity.Y, p.Velocity.X);
                        _batch.Draw(_pixel, p.Position, null, color, angle, new Vector2(1f, 0.5f), new Vector2(length, Math.Max(0.5f, size)), SpriteEffects.None, 0f);
                        break;
                    }
                    case DigFxKind.Ring:
                    {
                        const int dashes = 14;
                        float circumference = MathF.Tau * size;
                        float dash = Math.Max(0.8f, circumference / dashes * 0.55f);
                        for (int i = 0; i < dashes; i++)
                        {
                            float a = p.Rotation + i * MathF.Tau / dashes;
                            var at = p.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * size;
                            _batch.Draw(_pixel, at, null, color, a + MathF.PI / 2f, new Vector2(0.5f, 0.5f), new Vector2(dash, 0.8f), SpriteEffects.None, 0f);
                        }
                        break;
                    }
                }
            }
            _batch.End();
        }
    }
}
