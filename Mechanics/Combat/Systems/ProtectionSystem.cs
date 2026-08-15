using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class ProtectionSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<TimedDamageModifierComponent>())
            { var modifier = world.GetComponent<TimedDamageModifierComponent>(entity); modifier.Remaining -= deltaTime; if (modifier.Remaining <= 0f) remove.Add(entity); else world.AddComponent(entity, modifier); }
            foreach (var entity in remove) world.RemoveComponent<TimedDamageModifierComponent>(entity);
            foreach (var provider in world.Query<NearbyAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<NearbyAllyProtectionComponent>(provider);
                var origin = world.GetComponent<PositionComponent>(provider).Value;
                Entity nearest = null; float best = protection.Range * protection.Range;
                foreach (var candidate in world.Query<PositionComponent, FactionComponent, StatsComponent>())
                {
                    if (candidate.Id == provider.Id || world.GetComponent<FactionComponent>(candidate).Value != protection.AllyFaction || world.GetComponent<StatsComponent>(candidate).IsDead) continue;
                    float distance = Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value);
                    if (distance < best) { best = distance; nearest = candidate; }
                }
                if (nearest != null) world.AddComponent(nearest, new TimedDamageModifierComponent(protection.Multiplier, protection.Duration));
            }
            foreach (var provider in world.Query<AreaAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<AreaAllyProtectionComponent>(provider);
                Vector2 origin = world.GetComponent<PositionComponent>(provider).Value;
                foreach (var candidate in world.Query<PositionComponent, FactionComponent, StatsComponent>())
                {
                    if (candidate.Id == provider.Id || world.GetComponent<FactionComponent>(candidate).Value != protection.AllyFaction || world.GetComponent<StatsComponent>(candidate).IsDead) continue;
                    if (Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value) <= protection.Radius * protection.Radius)
                        world.AddComponent(candidate, new TimedDamageModifierComponent(protection.Multiplier, protection.Duration));
                }
            }
        }
    }
}
