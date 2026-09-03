using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Bulletproof Slope Surfing System:
    /// - Refreshes grounded state & abilities when on slope.
    /// - Fast explosive downhill surf acceleration when holding S / DOWN.
    /// - Clean directional jump launching.
    /// </summary>
    public class SlopeSurfingSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool crouchHeld = keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down);
            bool jumpJustPressed = keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space);

            foreach (var entity in world.Query<SlopeSurfingComponent, PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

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

                    // Check if player is standing/touching the slope surface
                    bool isTouchingSlope = MathF.Abs(feetY - slopeY) <= 14f;

                    if (isTouchingSlope)
                    {
                        // REFRESH GROUNDED STATE & ABILITIES (Jumps, Air Dash, Stamina Recharge)
                        world.AddComponent(entity, new GroundedComponent(true));
                        if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var phys))
                        {
                            phys.IsGrounded = true;
                            phys.AirJumpsRemaining = phys.MaxAirJumps;
                            phys.TimeSinceGrounded = 0f;
                            world.AddComponent(entity, phys);
                        }

                        // 1. Handle Jump from Slope
                        if (jumpJustPressed)
                        {
                            velocity.Value.Y = -440f;

                            float jumpDir = 0f;
                            if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) jumpDir = -1f;
                            else if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) jumpDir = 1f;
                            else jumpDir = MathF.Sign(velocity.Value.X);

                            if (jumpDir == 0f) jumpDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);

                            float currentSpeed = MathF.Abs(velocity.Value.X);
                            velocity.Value.X = jumpDir * MathF.Max(560f, currentSpeed * 1.30f);

                            surf.IsSurfing = false;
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
