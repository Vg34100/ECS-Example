using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Pickups.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pickups.Systems
{
    /// <summary>What happened to a pickup this frame.</summary>
    public readonly struct PickupEvent
    {
        public readonly Entity Pickup;
        /// <summary>Who collected it (null when it expired).</summary>
        public readonly Entity Collector;
        public readonly Vector2 Position;
        public readonly bool Expired;
        /// <summary>Health actually restored (heal pickups; 0 otherwise).</summary>
        public readonly float Healed;

        public PickupEvent(Entity pickup, Entity collector, Vector2 position, bool expired, float healed)
        {
            Pickup = pickup; Collector = collector; Position = position; Expired = expired; Healed = healed;
        }
    }

    /// <summary>
    /// Ages, attracts and collects <see cref="TimedPickupComponent"/>s, applies <see cref="HealPickupComponent"/> heals, and
    /// removes the pickups that were collected or ran out. The game calls <see cref="Step"/> from its own system with its
    /// own gate (pause etc.) and reacts to the returned events (popups, sounds). Generic: no game types.
    /// </summary>
    public static class TimedPickupSystem
    {
        /// <summary>Health a heal pickup gives a collector with <paramref name="maxHealth"/> (before the cap), times <paramref name="scale"/>.</summary>
        public static float HealAmount(in HealPickupComponent heal, float maxHealth, float scale = 1f) =>
            Math.Max(heal.Amount, heal.MaxHealthShare * maxHealth) * scale;

        /// <summary>
        /// One frame. <paramref name="centerOf"/> gives a collector's centre (default: its position);
        /// <paramref name="healScale"/> multiplies every heal (a difficulty rule).
        /// </summary>
        public static List<PickupEvent> Step(World world, float deltaTime, Func<World, Entity, Vector2> centerOf = null, float healScale = 1f)
        {
            var events = new List<PickupEvent>();
            if (deltaTime <= 0f) return events;
            var collectors = world.Query<PickupCollectorComponent, PositionComponent>().ToList();
            foreach (var entity in world.Query<TimedPickupComponent, PositionComponent>().ToList())
            {
                var pickup = world.GetComponent<TimedPickupComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                pickup.Age += deltaTime;
                if (pickup.Lifetime > 0f && pickup.Age >= pickup.Lifetime)
                {
                    events.Add(new PickupEvent(entity, null, position.Value, true, 0f));
                    world.RemoveEntity(entity);
                    continue;
                }
                bool heals = world.TryGetComponent<HealPickupComponent>(entity, out var heal);
                Entity nearest = null;
                float nearestDistance = float.MaxValue;
                Vector2 nearestCenter = Vector2.Zero;
                foreach (var collector in collectors)
                {
                    if (heals && !CanTakeHeal(world, collector, heal)) continue;
                    Vector2 center = centerOf != null ? centerOf(world, collector) : world.GetComponent<PositionComponent>(collector).Value;
                    float distance = Vector2.Distance(center, position.Value);
                    if (distance < nearestDistance) { nearest = collector; nearestDistance = distance; nearestCenter = center; }
                }
                if (nearest != null && nearestDistance <= pickup.CollectRadius)
                {
                    float healed = 0f;
                    if (heals && world.TryGetComponent<StatsComponent>(nearest, out var stats))
                    {
                        healed = stats.Heal(HealAmount(heal, stats.MaxHealth, healScale));
                        world.AddComponent(nearest, stats);
                    }
                    events.Add(new PickupEvent(entity, nearest, position.Value, false, healed));
                    world.RemoveEntity(entity);
                    continue;
                }
                if (nearest != null && nearestDistance <= pickup.MagnetRadius && nearestDistance > .01f)
                {
                    float step = Math.Min(nearestDistance, pickup.MagnetSpeed * deltaTime);
                    position.Value += (nearestCenter - position.Value) / nearestDistance * step;
                    world.AddComponent(entity, position);
                }
                world.AddComponent(entity, pickup);
            }
            return events;
        }

        /// <summary>A collector takes a heal unless it is dead, or full and the pickup waits for a hurt collector.</summary>
        private static bool CanTakeHeal(World world, Entity collector, in HealPickupComponent heal)
        {
            if (!world.TryGetComponent<StatsComponent>(collector, out var stats)) return !heal.OnlyWhenHurt;
            if (stats.IsDead) return false;
            return !heal.OnlyWhenHurt || stats.Health < stats.MaxHealth;
        }
    }
}
