using System;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class GlidingSystem
    {
        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool jumpHeld = keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up);

            foreach (var entity in world.Query<GlidingComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<GlidingComponent>(entity, out var glide) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
                {
                    isGrounded = physics.IsGrounded;
                }
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                {
                    isGrounded = grounded.IsGrounded;
                }

                bool hasStamina = true;
                bool containsStamina = world.TryGetComponent<StaminaComponent>(entity, out var stamina);
                if (containsStamina && stamina.CurrentStamina <= 0.05f)
                {
                    hasStamina = false;
                }

                bool canGlide = !isGrounded && velocity.Value.Y >= -20f && jumpHeld && hasStamina;

                if (canGlide)
                {
                    glide.IsGliding = true;

                    // Drain stamina over time while gliding & set recharge delay
                    if (containsStamina)
                    {
                        stamina.CurrentStamina = MathF.Max(0f, stamina.CurrentStamina - 0.35f * deltaTime);
                        stamina.RechargeDelayTimer = 0.40f;
                        world.AddComponent(entity, stamina);
                    }

                    // Smooth fall velocity capping
                    if (velocity.Value.Y > glide.MaxFallSpeed)
                    {
                        velocity.Value.Y = MathHelper.Lerp(velocity.Value.Y, glide.MaxFallSpeed, deltaTime * 8.5f);
                    }

                    // Enhanced air steering momentum
                    float horizontalInput = 0f;
                    if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) horizontalInput -= 1f;
                    if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) horizontalInput += 1f;

                    if (horizontalInput != 0f)
                    {
                        velocity.Value.X = MathHelper.Lerp(velocity.Value.X, horizontalInput * 320f, deltaTime * 6.0f);
                    }

                    world.AddComponent(entity, velocity);
                }
                else
                {
                    glide.IsGliding = false;
                }

                world.AddComponent(entity, glide);
            }
        }
    }
}
