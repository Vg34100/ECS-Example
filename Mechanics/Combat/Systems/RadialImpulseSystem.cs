using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Resolves a reusable radial impulse without knowing an enemy class or presentation.</summary>
    public class RadialImpulseSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();
            foreach (var impulseEntity in world.Query<RadialImpulseComponent, PositionComponent>())
            {
                var impulse = world.GetComponent<RadialImpulseComponent>(impulseEntity);
                Vector2 center = world.GetComponent<PositionComponent>(impulseEntity).Value;
                foreach (var target in world.Query<FactionComponent, PositionComponent>())
                {
                    if (world.GetComponent<FactionComponent>(target).Value != impulse.TargetFaction) continue;
                    if (world.TryGetComponent<StatsComponent>(target, out var stats) && stats.IsDead) continue;
                    Vector2 away = world.GetComponent<PositionComponent>(target).Value - center;
                    float distance = away.Length();
                    if (distance > impulse.Radius || distance < .001f) continue;
                    world.AddComponent(target, new KnockbackComponent(Vector2.Normalize(away) * impulse.Strength * (1f - distance / impulse.Radius), impulse.Decay));
                }
                remove.Add(impulseEntity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
