using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class GravityZoneSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var zoneEntity in world.Query<GravityZoneComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos) ||
                    !world.TryGetComponent<GravityZoneComponent>(zoneEntity, out var zone))
                    continue;

                Rectangle zoneBounds = new Rectangle(
                    (int)zonePos.Value.X + zone.ZoneArea.X,
                    (int)zonePos.Value.Y + zone.ZoneArea.Y,
                    zone.ZoneArea.Width,
                    zone.ZoneArea.Height
                );

                foreach (var actorEntity in world.Query<VelocityComponent, PositionComponent>())
                {
                    if (actorEntity.Id == zoneEntity.Id) continue;
                    if (!world.TryGetComponent<PositionComponent>(actorEntity, out var actorPos) ||
                        !world.TryGetComponent<VelocityComponent>(actorEntity, out var actorVel))
                        continue;

                    if (zoneBounds.Contains((int)actorPos.Value.X, (int)actorPos.Value.Y))
                    {
                        // Strong inverted upward gravity pull inside cave
                        actorVel.Value.Y += zone.GravityVector.Y * deltaTime;
                        world.AddComponent(actorEntity, actorVel);
                        world.AddComponent(actorEntity, new InvertedGravityStateComponent(true));
                    }
                    else
                    {
                        if (world.HasComponent<InvertedGravityStateComponent>(actorEntity))
                        {
                            world.RemoveComponent<InvertedGravityStateComponent>(actorEntity);
                        }
                    }
                }
            }
        }
    }
}
