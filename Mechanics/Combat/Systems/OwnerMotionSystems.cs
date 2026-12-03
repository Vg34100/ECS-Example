using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using Microsoft.Xna.Framework;
using System;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class ReturnToOwnerSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ReturnToOwnerComponent, PositionComponent, VelocityComponent>().ToList())
            {
                var behavior = world.GetComponent<ReturnToOwnerComponent>(entity);
                behavior.OutboundRemaining -= deltaTime;
                if (behavior.OutboundRemaining <= 0f)
                {
                    var owner = EntityLookup.Find(world, behavior.OwnerId);
                    if (owner != null && world.TryGetComponent<PositionComponent>(owner, out var ownerPosition))
                    {
                        var position = world.GetComponent<PositionComponent>(entity);
                        Vector2 direction = ownerPosition.Value - position.Value;
                        // A returning projectile has fulfilled its path. Remove it before its
                        // steering can oscillate through the owner/collider every frame.
                        if (direction.LengthSquared() <= 26f * 26f)
                        {
                            world.RemoveEntity(entity);
                            continue;
                        }
                        if (direction.LengthSquared() > .01f)
                        {
                            direction.Normalize();
                            world.AddComponent(entity, new VelocityComponent(direction.X * behavior.ReturnSpeed, direction.Y * behavior.ReturnSpeed));
                        }
                    }
                    else world.RemoveEntity(entity);
                }
                world.AddComponent(entity, behavior);
            }
        }
    }

    public class OrbitOwnerSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<OrbitOwnerComponent, PositionComponent>())
            {
                var orbit = world.GetComponent<OrbitOwnerComponent>(entity);
                var owner = EntityLookup.Find(world, orbit.OwnerId);
                if (owner == null || !world.TryGetComponent<PositionComponent>(owner, out var ownerPosition)) continue;
                orbit.Angle += orbit.AngularSpeed * deltaTime;
                Vector2 offset = new Vector2(MathF.Cos(orbit.Angle), MathF.Sin(orbit.Angle)) * orbit.Radius;
                world.AddComponent(entity, new PositionComponent(ownerPosition.Value.X + offset.X, ownerPosition.Value.Y + offset.Y));
                world.AddComponent(entity, orbit);
            }
        }
    }
}
