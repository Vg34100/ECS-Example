using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class SonarPulseSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own SpriteBatch (the white pixel is shared).</summary>
        public void Dispose() => _spriteBatch?.Dispose();

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private KeyboardState _previousKeyboard;
        private readonly List<Entity> _expiredPulses = new List<Entity>();

        public SonarPulseSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem = null)
        {
            _graphicsDevice = graphicsDevice;
            _cameraSystem = cameraSystem;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool pulseTriggered = (keyboard.IsKeyDown(Keys.Q) && !_previousKeyboard.IsKeyDown(Keys.Q)) ||
                                  (keyboard.IsKeyDown(Keys.R) && !_previousKeyboard.IsKeyDown(Keys.R));
            _expiredPulses.Clear();

            // 1. Emit pulse from player on key press
            if (pulseTriggered)
            {
                foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
                {
                    if (world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos))
                    {
                        var pulse = world.CreateEntity();
                        world.AddComponent(pulse, new SonarPulseComponent(playerPos.Value, maxRadius: 420f, expandSpeed: 580f));
                        break;
                    }
                }
            }

            // 2. Update expanding sonar waves
            foreach (var pulseEntity in world.Query<SonarPulseComponent>())
            {
                if (!world.TryGetComponent<SonarPulseComponent>(pulseEntity, out var pulse))
                    continue;

                pulse.CurrentRadius += pulse.ExpandSpeed * deltaTime;

                // Check intersection with resonance gates
                foreach (var gateEntity in world.Query<ResonanceGateComponent, PositionComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(gateEntity, out var gatePos) ||
                        !world.TryGetComponent<ResonanceGateComponent>(gateEntity, out var gate))
                        continue;

                    float dist = Vector2.Distance(pulse.Origin, gatePos.Value);
                    if (dist <= pulse.CurrentRadius + 40f)
                    {
                        gate.IsOpen = true;
                        world.AddComponent(gateEntity, gate);
                    }
                }

                if (pulse.CurrentRadius >= pulse.MaxRadius)
                {
                    _expiredPulses.Add(pulseEntity);
                }
                else
                {
                    world.AddComponent(pulseEntity, pulse);
                }
            }

            foreach (var expired in _expiredPulses)
            {
                world.RemoveEntity(expired);
            }

            _previousKeyboard = keyboard;
        }

        public void Draw(World world)
        {
            Matrix transform = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;
            _spriteBatch.Begin(transformMatrix: transform, samplerState: SamplerState.PointClamp);

            foreach (var pulseEntity in world.Query<SonarPulseComponent>())
            {
                if (!world.TryGetComponent<SonarPulseComponent>(pulseEntity, out var pulse))
                    continue;

                float alpha = MathHelper.Clamp(1f - (pulse.CurrentRadius / pulse.MaxRadius), 0f, 1f);
                Color ringColor = pulse.WaveColor * alpha;

                DrawVectorCircle(pulse.Origin, pulse.CurrentRadius, ringColor, thickness: 3, segments: 28);
            }

            _spriteBatch.End();
        }

        private void DrawVectorCircle(Vector2 center, float radius, Color color, int thickness, int segments)
        {
            float step = MathF.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a1 = i * step;
                float a2 = (i + 1) * step;

                Vector2 p1 = center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius;
                Vector2 p2 = center + new Vector2(MathF.Cos(a2), MathF.Sin(a2)) * radius;

                DrawLine(p1, p2, color, thickness);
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
