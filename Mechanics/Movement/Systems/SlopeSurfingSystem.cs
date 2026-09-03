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
    /// Clean, Intuitive Slope Surfing System:
    /// - Normal walking/standing when on slope.
    /// - Surfing downhill ONLY when holding S / DOWN.
    /// - Clean natural jumping along current movement direction.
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

                // Check if player's X position is over a VectorSlopeComponent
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
                    bool isTouchingSlope = MathF.Abs(feetY - slopeY) <= 12f;

                    if (isTouchingSlope)
                    {
                        // 1. Handle Jump from Slope
                        if (jumpJustPressed)
                        {
                            // Jump upwards while preserving current horizontal momentum!
                            velocity.Value.Y = -420f;

                            // If holding a direction key, direct momentum towards that key
                            if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
                            {
                                velocity.Value.X = -MathF.Max(260f, MathF.Abs(velocity.Value.X));
                            }
                            else if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
                            {
                                velocity.Value.X = MathF.Max(260f, MathF.Abs(velocity.Value.X));
                            }

                            surf.IsSurfing = false;
                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, surf);
                            continue;
                        }

                        // 2. Handle Slope Surfing Stance (Holding S / DOWN)
                        if (crouchHeld)
                        {
                            surf.IsSurfing = true;

                            // Gently align feet to slope height
                            pos.Value.Y = slopeY - 34f;

                            // Vector slope direction (downhill direction)
                            float downhillDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);
                            if (downhillDir == 0f) downhillDir = 1f;

                            // Accelerate downhill velocity smoothly
                            velocity.Value.X += downhillDir * 650f * deltaTime;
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
