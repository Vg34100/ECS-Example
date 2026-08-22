using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class WindZoneSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var zoneEntity in world.Query<WindZoneComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<WindZoneComponent>(zoneEntity, out var wind) ||
                    !world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos))
                    continue;

                Rectangle absoluteZone = new Rectangle(
                    (int)zonePos.Value.X + wind.ZoneArea.X,
                    (int)zonePos.Value.Y + wind.ZoneArea.Y,
                    wind.ZoneArea.Width,
                    wind.ZoneArea.Height
                );

                foreach (var actorEntity in world.Query<VelocityComponent, PositionComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(actorEntity, out var actorPos) ||
                        !world.TryGetComponent<VelocityComponent>(actorEntity, out var velocity))
                        continue;

                    if (absoluteZone.Contains((int)actorPos.Value.X, (int)actorPos.Value.Y))
                    {
                        bool isGliding = false;
                        if (world.TryGetComponent<GlidingComponent>(actorEntity, out var glide))
                        {
                            isGliding = glide.IsGliding;
                        }

                        if (!wind.GlidingOnly || isGliding)
                        {
                            // Apply smooth wind acceleration force
                            velocity.Value += wind.ForceVector * deltaTime;

                            // If updraft, ensure upward velocity boost
                            if (wind.ForceVector.Y < 0f && velocity.Value.Y > wind.ForceVector.Y * 0.5f)
                            {
                                velocity.Value.Y = MathHelper.Lerp(velocity.Value.Y, wind.ForceVector.Y * 0.5f, deltaTime * 6f);
                            }

                            world.AddComponent(actorEntity, velocity);
                        }
                    }
                }
            }
        }
    }
}
