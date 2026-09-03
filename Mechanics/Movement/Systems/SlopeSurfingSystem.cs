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

                    // If close to slope surface or holding crouch downhill
                    if (crouchHeld || (pos.Value.Y >= slopeY - 45f && pos.Value.Y <= slopeY + 20f))
                    {
                        surf.IsSurfing = true;

                        // Snap feet smoothly to exact diagonal slope line
                        pos.Value.Y = slopeY - 34f;

                        // Continuous downhill acceleration along slope vector
                        velocity.Value.X += 720f * deltaTime;
                        velocity.Value.Y = 0f;

                        // Explosive Slope Launch Jump off slope lip!
                        if (jumpJustPressed)
                        {
                            float currentSpeed = MathF.Abs(velocity.Value.X);
                            velocity.Value.Y = -480f;
                            velocity.Value.X = MathF.Max(640f, currentSpeed * 1.35f);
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
