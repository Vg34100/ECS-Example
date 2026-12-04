using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Ticks <see cref="TimedDamageModifierComponent"/>s and lets protector entities refresh them on allies.
    /// When several modifiers overlap, the strongest (lowest multiplier) wins; a provided modifier ends as soon as
    /// its provider dies.
    /// </summary>
    public class ProtectionSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<TimedDamageModifierComponent>())
            {
                var modifier = world.GetComponent<TimedDamageModifierComponent>(entity);
                modifier.Remaining -= deltaTime;
                if (modifier.Remaining <= 0f || !ProviderAlive(world, modifier.ProviderId)) remove.Add(entity);
                else world.AddComponent(entity, modifier);
            }
            foreach (var entity in remove) world.RemoveComponent<TimedDamageModifierComponent>(entity);
            foreach (var provider in world.Query<NearbyAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<NearbyAllyProtectionComponent>(provider);
                var origin = world.GetComponent<PositionComponent>(provider).Value;
                bool escorting = world.TryGetComponent<EscortAllyComponent>(provider, out var escort);
                int wantedId = escorting ? escort.AllyId : protection.ProtectedEntityId;
                Entity target = EntityLookup.Find(world, wantedId);
                if (!IsProtectable(world, provider, target, protection.AllyFaction))
                {
                    target = null;
                    // An escort's ward is chosen by its movement; without one there is nobody to shield.
                    if (!escorting)
                    {
                        float best = float.MaxValue;
                        foreach (var candidate in world.Query<PositionComponent, FactionComponent, StatsComponent>())
                        {
                            if (!IsProtectable(world, provider, candidate, protection.AllyFaction)) continue;
                            float distance = Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value);
                            if (distance < best) { best = distance; target = candidate; }
                        }
                    }
                }
                if ((target?.Id ?? -1) != protection.ProtectedEntityId)
                {
                    protection.ProtectedEntityId = target?.Id ?? -1;
                    world.AddComponent(provider, protection);
                }
                if (target != null) Apply(world, target, protection.Multiplier, protection.Duration, provider.Id);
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
                        Apply(world, candidate, protection.Multiplier, protection.Duration, provider.Id);
                }
            }
        }

        /// <summary>Refreshes a modifier on <paramref name="target"/> unless a stronger one is already running.</summary>
        private static void Apply(World world, Entity target, float multiplier, float duration, int providerId)
        {
            if (world.TryGetComponent<TimedDamageModifierComponent>(target, out var existing) && existing.Multiplier < multiplier) return;
            world.AddComponent(target, new TimedDamageModifierComponent(multiplier, duration, providerId));
        }

        private static bool IsProtectable(World world, Entity provider, Entity target, Faction allyFaction) =>
            target != null && target.Id != provider.Id &&
            world.TryGetComponent<FactionComponent>(target, out var faction) && faction.Value == allyFaction &&
            world.TryGetComponent<StatsComponent>(target, out var stats) && !stats.IsDead &&
            !world.HasComponent<NearbyAllyProtectionComponent>(target) && !world.HasComponent<AreaAllyProtectionComponent>(target);

        private static bool ProviderAlive(World world, int providerId)
        {
            if (providerId < 0) return true;
            Entity provider = EntityLookup.Find(world, providerId);
            return provider != null && !(world.TryGetComponent<StatsComponent>(provider, out var stats) && stats.IsDead);
        }
    }
}
