using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Applies a reusable vortex force while retaining each target's own movement intent.</summary>
    public class VortexForceSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var vortexEntity in world.Query<VortexForceComponent, PositionComponent>())
            {
                var vortex = world.GetComponent<VortexForceComponent>(vortexEntity);
                vortex.Remaining -= deltaTime;
                if (vortex.Remaining <= 0f) { remove.Add(vortexEntity); continue; }
                Vector2 center = world.GetComponent<PositionComponent>(vortexEntity).Value;
                foreach (var target in world.Query<FactionComponent, PositionComponent, VelocityComponent>())
                {
                    if (world.GetComponent<FactionComponent>(target).Value != vortex.TargetFaction) continue;
                    if (world.TryGetComponent<StatsComponent>(target, out var stats) && stats.IsDead) continue;
                    var position = world.GetComponent<PositionComponent>(target);
                    Vector2 targetCenter = Center(world, target, position.Value);
                    Vector2 offset = center - targetCenter;
                    float distance = offset.Length();
                    if (distance < 3f || distance > vortex.Radius) continue;
                    Vector2 inward = offset / distance;
                    Vector2 tangent = new Vector2(-inward.Y, inward.X) * (target.Id % 2 == 0 ? 1f : -1f);
                    float influence = 1f - distance / vortex.Radius;
                    float coreResistance = MathHelper.Clamp((distance - vortex.CoreRadius) / 64f, .10f, 1f);
                    Vector2 force = inward * (vortex.PullStrength * .32f * influence * coreResistance) +
                                    tangent * (vortex.PullStrength * .62f * (.25f + influence * .75f));
                    Vector2 displacement = force * deltaTime;
                    position.Value += displacement;
                    var velocity = world.GetComponent<VelocityComponent>(target);
                    velocity.Value += displacement * 2f;
                    world.AddComponent(target, position);
                    world.AddComponent(target, velocity);
                }
                world.AddComponent(vortexEntity, vortex);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

        private static Vector2 Center(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
            return position;
        }
    }
}
