using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Escort.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Escort.Systems
{
    /// <summary>Moves <see cref="EscortPayloadComponent"/> entities along their path while escorted and not blocked.</summary>
    public class EscortPayloadSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public EscortPayloadSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<EscortPayloadComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var payload = world.GetComponent<EscortPayloadComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = EntityBounds.Center(world, entity, position.Value);
                payload.LeaderNear = AnyWithin(world, center, payload.LeashRadius, leaders: true, payload.BlockingFaction);
                payload.Blocked = AnyWithin(world, center, payload.BlockRadius, leaders: false, payload.BlockingFaction);
                Vector2 moved = Advance(ref payload, center, payload.LeaderNear && !payload.Blocked, deltaTime);
                position.Value += moved - center;
                world.AddComponent(entity, position);
                world.AddComponent(entity, payload);
            }
        }

        /// <summary>
        /// One step of the rule: when <paramref name="canMove"/>, travel up to Speed * dt along the path (through as many
        /// waypoints as that covers). Returns the new center. Pure, for tests.
        /// </summary>
        public static Vector2 Advance(ref EscortPayloadComponent payload, Vector2 center, bool canMove, float deltaTime)
        {
            payload.Moving = false;
            if (payload.Arrived || payload.Path == null || payload.NextWaypoint >= payload.Path.Length) { payload.Arrived = true; return center; }
            if (!canMove || deltaTime <= 0f || payload.Speed <= 0f) return center;
            float budget = payload.Speed * deltaTime;
            while (budget > 0f && payload.NextWaypoint < payload.Path.Length)
            {
                Vector2 target = payload.Path[payload.NextWaypoint];
                Vector2 offset = target - center;
                float distance = offset.Length();
                if (distance <= budget)
                {
                    center = target;
                    budget -= distance;
                    payload.Travelled += distance;
                    payload.NextWaypoint++;
                    continue;
                }
                center += offset / distance * budget;
                payload.Travelled += budget;
                budget = 0f;
            }
            payload.Moving = true;
            if (payload.NextWaypoint >= payload.Path.Length) { payload.Arrived = true; payload.Travelled = payload.TotalLength; }
            return center;
        }

        private static bool AnyWithin(World world, Vector2 center, float radius, bool leaders, Faction blockingFaction)
        {
            if (radius <= 0f) return false;
            float r2 = radius * radius;
            if (leaders)
            {
                foreach (var e in world.Query<PlayerComponent, PositionComponent>())
                {
                    if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                    if (Vector2.DistanceSquared(EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value), center) <= r2) return true;
                }
                return false;
            }
            foreach (var e in world.Query<FactionComponent, PositionComponent>())
            {
                if (world.GetComponent<FactionComponent>(e).Value != blockingFaction) continue;
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                if (Vector2.DistanceSquared(EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value), center) <= r2) return true;
            }
            return false;
        }
    }
}
