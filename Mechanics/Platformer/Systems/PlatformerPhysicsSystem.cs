using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Platformer.Systems
{
    /// <summary>
    /// System that handles platformer-specific physics
    /// </summary>
    public class PlatformerPhysicsSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<PlatformerPhysicsComponent, VelocityComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                {
                    if (world.TryGetComponent<VelocityComponent>(entity, out var deadVel))
                    {
                        deadVel.Value = Vector2.Zero;
                        world.AddComponent(entity, deadVel);
                    }
                    continue;
                }

                if (!world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
                    continue;

                if (!world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                // Sync grounded state from CollisionSystem's GroundedComponent
                if (world.TryGetComponent<GroundedComponent>(entity, out var groundedComp))
                {
                    physics.IsGrounded = groundedComp.IsGrounded;
                }

                physics.WasGrounded = physics.IsGrounded;

                if (!physics.IsGrounded)
                {
                    physics.TimeSinceGrounded += deltaTime;

                    if (velocity.Value.Y >= 0)
                    {
                        physics.IsJumping = false;
                    }
                }
                else
                {
                    physics.TimeSinceGrounded = 0f;
                    physics.AirJumpsRemaining = physics.MaxAirJumps;

                    if (!physics.WasGrounded)
                    {
                        physics.IsJumping = false;
                    }
                }

                physics.TimeSinceJumpPressed += deltaTime;

                // Apply gravity unless inverted gravity or slingshot boost is active
                if (!physics.IsGrounded)
                {
                    if (world.HasComponent<InvertedGravityStateComponent>(entity) || world.HasComponent<SlingshotLaunchBoostComponent>(entity))
                    {
                        // Custom gravity/momentum handled by specialized systems
                    }
                    else
                    {
                        velocity.Value.Y += physics.Gravity * deltaTime;

                        if (velocity.Value.Y > physics.MaxFallSpeed)
                        {
                            velocity.Value.Y = physics.MaxFallSpeed;
                        }
                    }
                }

                // Auto-jump from buffer
                if (physics.HasJumpBuffer && physics.CanJump && physics.IsGrounded)
                {
                    PerformJump(ref physics, ref velocity);
                }

                world.AddComponent(entity, physics);
                world.AddComponent(entity, velocity);
            }
        }

        public bool Jump(World world, Entity entity)
        {
            if (!world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
                return false;

            if (!world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                return false;

            physics.TimeSinceJumpPressed = 0f;

            if (physics.CanJump)
            {
                PerformJump(ref physics, ref velocity);
                world.AddComponent(entity, physics);
                world.AddComponent(entity, velocity);
                return true;
            }

            world.AddComponent(entity, physics);
            return false;
        }

        public void ReleaseJump(World world, Entity entity)
        {
            if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics) &&
                world.TryGetComponent<VelocityComponent>(entity, out var velocity))
            {
                if (physics.IsJumping && velocity.Value.Y < 0)
                {
                    velocity.Value.Y *= physics.MinJumpMultiplier;
                    physics.IsJumping = false;
                    world.AddComponent(entity, physics);
                    world.AddComponent(entity, velocity);
                }
            }
        }

        public void SetGrounded(World world, Entity entity, bool isGrounded)
        {
            if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
            {
                physics.IsGrounded = isGrounded;
                world.AddComponent(entity, physics);
            }
        }

        private void PerformJump(ref PlatformerPhysicsComponent physics, ref VelocityComponent velocity)
        {
            if (physics.IsGrounded)
            {
                velocity.Value.Y = -physics.JumpForce;
                physics.IsJumping = true;
                physics.IsGrounded = false;
                physics.TimeSinceGrounded = 999f;
            }
            else if (physics.AirJumpsRemaining > 0)
            {
                velocity.Value.Y = -physics.JumpForce;
                physics.AirJumpsRemaining--;
                physics.IsJumping = true;
            }
        }
    }
}
