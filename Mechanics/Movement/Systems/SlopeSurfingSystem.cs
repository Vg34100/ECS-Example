using System;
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

                    // Player is touching the slope surface
                    if (pos.Value.Y >= slopeY - 45f && pos.Value.Y <= slopeY + 25f)
                    {
                        // Snap feet smoothly to exact diagonal slope line
                        pos.Value.Y = slopeY - 34f;

                        // Jump off slope in the player's intended movement/facing direction!
                        if (jumpJustPressed)
                        {
                            float jumpDir = 0f;
                            if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) jumpDir = -1f;
                            else if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) jumpDir = 1f;
                            else jumpDir = MathF.Sign(velocity.Value.X);

                            if (jumpDir == 0f) jumpDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);

                            float currentSpeed = MathF.Abs(velocity.Value.X);
                            velocity.Value.Y = -460f;
                            velocity.Value.X = jumpDir * MathF.Max(520f, currentSpeed * 1.30f);
                            surf.IsSurfing = false;

                            world.AddComponent(entity, pos);
                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, surf);
                            continue;
                        }

                        // ONLY activate slope surfing & downhill acceleration when holding S / DOWN!
                        if (crouchHeld)
                        {
                            surf.IsSurfing = true;

                            // Downhill slope direction vector
                            float downhillDir = MathF.Sign(activeSlope.PointB.X - activeSlope.PointA.X);
                            velocity.Value.X += downhillDir * 780f * deltaTime;
                        }
                        else
                        {
                            surf.IsSurfing = false;
                        }

                        world.AddComponent(entity, pos);
                        world.AddComponent(entity, velocity);
                        world.AddComponent(entity, surf);
                        continue;
                    }
                }

                surf.IsSurfing = false;
                world.AddComponent(entity, surf);
            }

            _previousKeyboard = keyboard;
        }
    }
}
