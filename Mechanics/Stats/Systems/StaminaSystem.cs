using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Stats.Systems
{
    public class StaminaSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<StaminaComponent>())
            {
                if (!world.TryGetComponent<StaminaComponent>(entity, out var stamina))
                    continue;

                if (stamina.RechargeDelayTimer > 0f)
                {
                    stamina.RechargeDelayTimer -= deltaTime;
                }

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics))
                {
                    isGrounded = physics.IsGrounded;
                }
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                {
                    isGrounded = grounded.IsGrounded;
                }

                if (isGrounded && stamina.RechargeDelayTimer <= 0f && stamina.CurrentStamina < stamina.TotalMaxStamina)
                {
                    stamina.CurrentStamina = MathHelper.Min(stamina.TotalMaxStamina, stamina.CurrentStamina + stamina.RechargeRatePerSecond * deltaTime);
                }

                world.AddComponent(entity, stamina);
            }
        }
    }
}
