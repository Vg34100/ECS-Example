using System;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class SlopeSurfingSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool crouchHeld = keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down);
            bool jumpJustPressed = keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space);

            foreach (var entity in world.Query<SlopeSurfingComponent, PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                // Update slope jump cooldown
                if (surf.JumpCooldownTimer > 0f)
                {
                    surf.JumpCooldownTimer -= deltaTime;
                    world.AddComponent(entity, surf);
                    continue; // Skip slope snapping while airborne from slope jump!
                }

                bool isOnSlope = false;
                VectorSlopeComponent activeSlope = default;

                foreach (var slopeEntity in world.Query<VectorSlopeComponent>())
                {
                    if (world.TryGetComponent<VectorSlopeComponent>(slopeEntity, out var slope) &&
                        slope.IsWithinX(pos.Value.X))
                    {
                        isOnSlope = true;
                        activeSlope = slope;
                        break;
                    }
                }

                if (isOnSlope)
                {
                    float slopeY = activeSlope.GetHeightAtX(pos.Value.X);
                    float feetY = pos.Value.Y + 34f;

                    // Check if player is touching the slope surface
                    bool isTouchingSlope = MathF.Abs(feetY - slopeY) <= 14f;

                    if (isTouchingSlope)
                    {
                        // Refresh grounded state & jump abilities
                        world.AddComponent(entity, new GroundedComponent(true));
                        if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var phys))
                        {
                            phys.IsGrounded = true;
                            phys.AirJumpsRemaining = phys.MaxAirJumps;
                            phys.TimeSinceGrounded = 0f;
                            world.AddComponent(entity, phys);
                        }

                        // 1. Handle Jump from Slope (Standard Walking Jump or High-Speed Surf Ramp Launch)
                        if (jumpJustPressed)
                        {
                            // Lift player's feet off the slope surface immediately to launch into the air
                            pos.Value.Y -= 12f;
                            velocity.Value.Y = -440f;

                            bool isLeftPressed = keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left);
                            bool isRightPressed = keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right);

                            if (surf.IsSurfing)
                            {
                                // High-Speed Slope Surf Launch Jump
                                float launchDir = isLeftPressed ? -1f : (isRightPressed ? 1f : MathF.Sign(velocity.Value.X));
                                if (launchDir == 0f) launchDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);

                                float speed = MathF.Abs(velocity.Value.X);
                                velocity.Value.X = launchDir * MathF.Max(560f, speed * 1.30f);
                            }
                            else
                            {
                                // Standard Walking Jump on Slope (Walk Left -> Jump Left, Walk Right -> Jump Right)
                                if (isLeftPressed)
                                {
                                    velocity.Value.X = -MathF.Max(260f, MathF.Abs(velocity.Value.X));
                                }
                                else if (isRightPressed)
                                {
                                    velocity.Value.X = MathF.Max(260f, MathF.Abs(velocity.Value.X));
                                }
                            }

                            surf.IsSurfing = false;
                            surf.JumpCooldownTimer = 0.22f; // Cooldown prevents slope snapping on frame +1

                            world.AddComponent(entity, pos);
                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, surf);
                            continue;
                        }

                        // 2. Handle Fast Downhill Slope Surfing (Holding S / DOWN)
                        if (crouchHeld)
                        {
                            surf.IsSurfing = true;

                            // Align feet smoothly to diagonal slope surface
                            pos.Value.Y = slopeY - 34f;

                            // Downhill slope direction vector
                            float downhillDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);
                            if (downhillDir == 0f) downhillDir = 1f;

                            // Rapid explosive downhill surf acceleration up to 750f speed!
                            float currentSpeed = MathF.Abs(velocity.Value.X);
                            float targetSurfSpeed = 750f;
                            float newSpeed = MathHelper.Clamp(currentSpeed + 1100f * deltaTime, 350f, targetSurfSpeed);

                            velocity.Value.X = downhillDir * newSpeed;
                            velocity.Value.Y = 0f;

                            world.AddComponent(entity, pos);
                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, surf);
                            continue;
                        }
                        else
                        {
                            // Standing/walking normally on slope
                            surf.IsSurfing = false;
                            pos.Value.Y = slopeY - 34f;
                            velocity.Value.Y = 0f;

                            world.AddComponent(entity, pos);
                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, surf);
                            continue;
                        }
                    }
                }

                surf.IsSurfing = false;
                world.AddComponent(entity, surf);
            }

            _previousKeyboard = keyboard;
        }
    }
}
