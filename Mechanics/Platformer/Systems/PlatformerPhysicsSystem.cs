using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Platformer.Systems
{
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

                // Sync grounded state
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

                // Apply gravity ONLY when NOT grounded, NOT slingshotting, and NOT inside Water Orb!
                if (!physics.IsGrounded)
                {
                    if (world.HasComponent<InvertedGravityStateComponent>(entity) ||
                        world.HasComponent<TetherStateComponent>(entity) ||
                        world.HasComponent<InWaterOrbComponent>(entity))
                    {
                        // Custom gravity/movement handled by specialized system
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
                if (velocity.Value.Y < 0 && physics.IsJumping)
                {
                    velocity.Value.Y *= 0.5f;
                    physics.IsJumping = false;

                    world.AddComponent(entity, physics);
                    world.AddComponent(entity, velocity);
                }
            }
        }

        public void SetGrounded(World world, Entity entity, bool grounded)
        {
            if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
            {
                physics.IsGrounded = grounded;
                if (grounded)
                {
                    physics.TimeSinceGrounded = 0f;
                    physics.AirJumpsRemaining = physics.MaxAirJumps;
                }
                world.AddComponent(entity, physics);
            }
        }

        private void PerformJump(ref PlatformerPhysicsComponent physics, ref VelocityComponent velocity)
        {
            // Off the ground and past coyote time: this jump spends an air jump.
            bool airJump = !physics.IsGrounded && physics.TimeSinceGrounded >= physics.CoyoteTime;
            if (airJump && physics.AirJumpsRemaining > 0) physics.AirJumpsRemaining--;
            velocity.Value.Y = -physics.JumpForce;
            physics.IsJumping = true;
            physics.IsGrounded = false;
            physics.TimeSinceGrounded = 999f;
        }
    }
}
