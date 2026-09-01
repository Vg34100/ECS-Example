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

            foreach (var entity in world.Query<SlopeSurfingComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics)) isGrounded = physics.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded)) isGrounded = grounded.IsGrounded;

                if (isGrounded && crouchHeld && MathF.Abs(velocity.Value.X) > 15f)
                {
                    surf.IsSurfing = true;

                    // Continuously build up kinetic surf momentum downhill
                    float dir = MathF.Sign(velocity.Value.X);
                    velocity.Value.X += dir * 520f * deltaTime;

                    // Slope Launch Jump off hill lip!
                    if (jumpJustPressed)
                    {
                        float currentSpeed = MathF.Abs(velocity.Value.X);
                        velocity.Value.Y = -460f;
                        velocity.Value.X = dir * MathF.Max(600f, currentSpeed * 1.30f);
                        surf.IsSurfing = false;
                    }

                    world.AddComponent(entity, velocity);
                }
                else
                {
                    surf.IsSurfing = false;
                }

                world.AddComponent(entity, surf);
            }

            _previousKeyboard = keyboard;
        }
    }
}
