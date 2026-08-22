using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class SonarPulseSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private KeyboardState _previousKeyboard;
        private readonly List<Entity> _expiredPulses = new List<Entity>();

        public SonarPulseSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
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
                        world.AddComponent(pulse, new SonarPulseComponent(playerPos.Value, maxRadius: 360f, expandSpeed: 520f));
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
                    if (dist <= pulse.CurrentRadius + 30f)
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

            // Remove expired pulses safely outside Query loop
            foreach (var expired in _expiredPulses)
            {
                world.RemoveEntity(expired);
            }

            _previousKeyboard = keyboard;
        }

        public void Draw(World world)
        {
            // SystemManager reflection auto-discovers Draw method
        }
    }
}
