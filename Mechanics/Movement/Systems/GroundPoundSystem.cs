using System;
using System.Linq;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Camera.Systems;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class GroundPoundSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool downPressed = (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) &&
                               !(_previousKeyboard.IsKeyDown(Keys.S) || _previousKeyboard.IsKeyDown(Keys.Down));

            foreach (var entity in world.Query<GroundPoundComponent, PositionComponent, VelocityComponent, GroundedComponent>().ToList())
            {
                if (!world.TryGetComponent<GroundPoundComponent>(entity, out var pound) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity) ||
                    !world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                    continue;

                // Reset ground pound if latched to slingshot, inside water, or on a slope!
                if (world.HasComponent<TetherStateComponent>(entity) ||
                    world.HasComponent<TetherCooldownComponent>(entity) ||
                    world.HasComponent<InWaterOrbComponent>(entity) ||
                    (world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) && surf.IsSurfing))
                {
                    if (pound.IsGroundPounding)
                    {
                        pound.IsGroundPounding = false;
                        world.AddComponent(entity, pound);
                    }
                    continue;
                }

                // Ground Pound triggers in mid-air when NOT slingshotting, NOT in water, NOT on slopes!
                if (!grounded.IsGrounded && downPressed && !pound.IsGroundPounding)
                {
                    pound.IsGroundPounding = true;
                    velocity.Value.X = 0f;
                    velocity.Value.Y = pound.SlamSpeed;

                    world.AddComponent(entity, pound);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                if (pound.IsGroundPounding)
                {
                    if (grounded.IsGrounded)
                    {
                        pound.IsGroundPounding = false;

                        // Shatter crates & breakable walls beneath player
                        Rectangle slamRect = new Rectangle((int)pos.Value.X - 20, (int)pos.Value.Y + 20, 66, 30);

                        foreach (var crateEntity in world.Query<DestructibleComponent, PositionComponent>().ToList())
                        {
                            if (world.TryGetComponent<PositionComponent>(crateEntity, out var cPos) &&
                                world.TryGetComponent<DestructibleComponent>(crateEntity, out var crate) && !crate.IsDestroyed)
                            {
                                Rectangle crateRect = new Rectangle((int)cPos.Value.X, (int)cPos.Value.Y, 48, 48);
                                if (slamRect.Intersects(crateRect))
                                {
                                    crate.IsDestroyed = true;
                                    world.AddComponent(crateEntity, crate);
                                    world.RemoveEntity(crateEntity); // Delete crate entity permanently!
                                }
                            }
                        }

                        CameraShakeSystem.TriggerShake(world, 0.45f);
                        HitStop.Trigger(world, 0.06f);

                        world.AddComponent(entity, pound);
                    }
                    else
                    {
                        velocity.Value.Y = pound.SlamSpeed;
                        world.AddComponent(entity, velocity);
                    }
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
