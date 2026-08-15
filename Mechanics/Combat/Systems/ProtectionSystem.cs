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
                Entity target = EntityLookup.Find(world, protection.ProtectedEntityId);
                bool targetValid = target != null && target.Id != provider.Id && world.TryGetComponent<FactionComponent>(target, out var targetFaction) && targetFaction.Value == protection.AllyFaction && world.TryGetComponent<StatsComponent>(target, out var targetStats) && !targetStats.IsDead && !world.HasComponent<NearbyAllyProtectionComponent>(target);
                if (!targetValid)
                {
                    target = null; float best = float.MaxValue;
                    foreach (var candidate in world.Query<PositionComponent, FactionComponent, StatsComponent>())
                    {
                        if (candidate.Id == provider.Id || world.GetComponent<FactionComponent>(candidate).Value != protection.AllyFaction || world.GetComponent<StatsComponent>(candidate).IsDead || world.HasComponent<NearbyAllyProtectionComponent>(candidate)) continue;
                        float distance = Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value);
                        if (distance < best) { best = distance; target = candidate; }
                    }
                    protection.ProtectedEntityId = target?.Id ?? -1;
                    world.AddComponent(provider, protection);
                }
                if (target != null) world.AddComponent(target, new TimedDamageModifierComponent(protection.Multiplier, protection.Duration));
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
