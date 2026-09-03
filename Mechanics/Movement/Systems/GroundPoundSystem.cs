using System;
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
            var keyboard = Keyboard.GetState();
            bool downPressed = (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) &&
                               !(_previousKeyboard.IsKeyDown(Keys.S) || _previousKeyboard.IsKeyDown(Keys.Down));

            foreach (var entity in world.Query<GroundPoundComponent, PositionComponent, VelocityComponent, GroundedComponent>())
            {
                if (!world.TryGetComponent<GroundPoundComponent>(entity, out var pound) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity) ||
                    !world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                    continue;

                // 1. NEVER ground pound if latched or launching from a slingshot!
                if (world.HasComponent<TetherStateComponent>(entity) || world.HasComponent<TetherCooldownComponent>(entity))
                {
                    pound.IsGroundPounding = false;
                    world.AddComponent(entity, pound);
                    continue;
                }

                // 2. NEVER ground pound if inside a Water Orb!
                bool isInWaterOrb = false;
                foreach (var orbEntity in world.Query<WaterOrbComponent, PositionComponent>())
                {
                    if (world.TryGetComponent<PositionComponent>(orbEntity, out var oPos) &&
                        world.TryGetComponent<WaterOrbComponent>(orbEntity, out var orb))
                    {
                        if (Vector2.Distance(pos.Value + new Vector2(13, 17), oPos.Value) <= orb.Radius)
                        {
                            isInWaterOrb = true;
                            break;
                        }
                    }
                }

                if (isInWaterOrb)
                {
                    pound.IsGroundPounding = false;
                    world.AddComponent(entity, pound);
                    continue;
                }

                // 3. NEVER ground pound if on a slope!
                bool isOnSlope = false;
                if (world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) && surf.IsSurfing)
                {
                    isOnSlope = true;
                }

                if (isOnSlope)
                {
                    pound.IsGroundPounding = false;
                    world.AddComponent(entity, pound);
                    continue;
                }

                // Ground Pound ONLY triggers in mid-air when NOT slingshotting, NOT in water, NOT on slopes!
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

                        // Shatter destructible crates beneath player
                        Rectangle slamRect = new Rectangle((int)pos.Value.X - 20, (int)pos.Value.Y + 20, 66, 30);

                        foreach (var crateEntity in world.Query<DestructibleComponent, PositionComponent>())
                        {
                            if (world.TryGetComponent<PositionComponent>(crateEntity, out var cPos) &&
                                world.TryGetComponent<DestructibleComponent>(crateEntity, out var crate) && !crate.IsDestroyed)
                            {
                                Rectangle crateRect = new Rectangle((int)cPos.Value.X, (int)cPos.Value.Y, 48, 48);
                                if (slamRect.Intersects(crateRect))
                                {
                                    crate.IsDestroyed = true;
                                    world.AddComponent(crateEntity, crate);
                                    world.RemoveComponent<ColliderComponent>(crateEntity);
                                }
                            }
                        }

                        CameraShakeSystem.TriggerShake(world, 0.45f);
                        HitStopSystem.TriggerHitStop(0.06f);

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
