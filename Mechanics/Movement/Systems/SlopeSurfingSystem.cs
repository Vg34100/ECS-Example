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
        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool crouchHeld = keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down);

            foreach (var entity in world.Query<SlopeSurfingComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics)) isGrounded = physics.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded)) isGrounded = grounded.IsGrounded;

                if (isGrounded && crouchHeld && System.MathF.Abs(velocity.Value.X) > 20f)
                {
                    surf.IsSurfing = true;

                    // Accelerate along surf direction
                    float dir = System.MathF.Sign(velocity.Value.X);
                    velocity.Value.X += dir * 350f * deltaTime;

                    world.AddComponent(entity, velocity);
                }
                else
                {
                    surf.IsSurfing = false;
                }

                world.AddComponent(entity, surf);
            }
        }
    }
}
