using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class AvatarRotationSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<AvatarRotationComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<AvatarRotationComponent>(entity, out var rotation) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                float targetAngle = 0f;

                // Check if gliding
                if (world.TryGetComponent<GlidingComponent>(entity, out var glide) && glide.IsGliding)
                {
                    // Tilt downward or upward based on glide direction & velocity
                    targetAngle = MathHelper.Clamp(velocity.Value.X * 0.0018f, -0.45f, 0.45f);
                }
                else if (world.TryGetComponent<SlopeSurfingComponent>(entity, out var surf) && surf.IsSurfing)
                {
                    // Tilt forward steeply when slope surfing
                    targetAngle = MathF.Sign(velocity.Value.X) * 0.35f;
                }
                else if (MathF.Abs(velocity.Value.X) > 15f)
                {
                    // Slight running tilt
                    targetAngle = MathF.Sign(velocity.Value.X) * 0.12f;
                }

                rotation.TargetRotation = targetAngle;
                rotation.CurrentRotation = MathHelper.Lerp(rotation.CurrentRotation, rotation.TargetRotation, deltaTime * rotation.RotationSpeed);

                world.AddComponent(entity, rotation);
            }
        }
    }
}
