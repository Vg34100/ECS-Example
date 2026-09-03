using System;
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
            var keyboard = Keyboard.GetState();
            bool jumpPressed = keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space);

            foreach (var orbEntity in world.Query<WaterOrbComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(orbEntity, out var orbPos) ||
                    !world.TryGetComponent<WaterOrbComponent>(orbEntity, out var orb))
                    continue;

                foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                        !world.TryGetComponent<VelocityComponent>(playerEntity, out var vel))
                        continue;

                    float dist = Vector2.Distance(pPos.Value + new Vector2(13, 17), orbPos.Value);

                    if (dist <= orb.Radius)
                    {
                        // Strong water buoyancy drag: instantly dampen high falling velocity!
                        vel.Value.Y = MathHelper.Clamp(vel.Value.Y * 0.25f, -360f, 120f);
                        vel.Value.X *= 0.85f;

                        // W / UP swims UPWARD in water!
                        if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up))
                        {
                            vel.Value.Y -= 480f * deltaTime;
                        }
                        if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down))
                        {
                            vel.Value.Y += 480f * deltaTime;
                        }
                        if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
                        {
                            vel.Value.X -= 480f * deltaTime;
                        }
                        if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
                        {
                            vel.Value.X += 480f * deltaTime;
                        }

                        // Jump launch out of water orb!
                        if (jumpPressed)
                        {
                            Vector2 launchDir = vel.Value.Length() > 20f ? Vector2.Normalize(vel.Value) : new Vector2(0f, -1f);
                            vel.Value = launchDir * orb.LaunchSpeed;
                        }

                        world.AddComponent(playerEntity, vel);
                    }
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
