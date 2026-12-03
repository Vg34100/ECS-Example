using System;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class WaterOrbSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool jumpPressed = keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space);

            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var vel))
                    continue;

                bool insideAnyOrb = false;

                foreach (var orbEntity in world.Query<WaterOrbComponent, PositionComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(orbEntity, out var orbPos) ||
                        !world.TryGetComponent<WaterOrbComponent>(orbEntity, out var orb))
                        continue;

                    float dist = Vector2.Distance(pPos.Value + new Vector2(13, 17), orbPos.Value);

                    if (dist <= orb.Radius)
                    {
                        insideAnyOrb = true;

                        if (!world.HasComponent<InWaterOrbComponent>(playerEntity))
                        {
                            world.AddComponent(playerEntity, new InWaterOrbComponent());
                        }

                        // 4-Directional Zero-G Swimming Controls
                        Vector2 swimDir = Vector2.Zero;
                        if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) swimDir.Y -= 1f;
                        if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) swimDir.Y += 1f;
                        if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) swimDir.X -= 1f;
                        if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) swimDir.X += 1f;

                        if (swimDir != Vector2.Zero)
                        {
                            swimDir.Normalize();
                            vel.Value = swimDir * 380f;
                        }
                        else
                        {
                            vel.Value *= 0.88f; // Floating water resistance
                        }

                        // Jump launch out of water orb!
                        if (jumpPressed)
                        {
                            Vector2 launchDir = swimDir != Vector2.Zero ? swimDir : new Vector2(0f, -1f);
                            vel.Value = launchDir * orb.LaunchSpeed;
                            world.RemoveComponent<InWaterOrbComponent>(playerEntity);
                        }

                        world.AddComponent(playerEntity, vel);
                        break;
                    }
                }

                if (!insideAnyOrb && world.HasComponent<InWaterOrbComponent>(playerEntity))
                {
                    world.RemoveComponent<InWaterOrbComponent>(playerEntity);
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
