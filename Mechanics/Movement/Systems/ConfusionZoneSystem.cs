using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>Arms and expires confusion zones, confuses movers inside them, and counts confusion down.</summary>
    public class ConfusionZoneSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public ConfusionZoneSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            var expired = new List<Entity>();
            var zones = new List<(Vector2 Center, float Radius, float Linger)>();
            foreach (var entity in world.Query<ConfusionZoneComponent, PositionComponent>().ToList())
            {
                var zone = world.GetComponent<ConfusionZoneComponent>(entity);
                if (zone.ArmDelay > 0f) zone.ArmDelay = Math.Max(0f, zone.ArmDelay - deltaTime);
                else
                {
                    zone.Lifetime -= deltaTime;
                    if (zone.Lifetime <= 0f) { expired.Add(entity); continue; }
                    zones.Add((world.GetComponent<PositionComponent>(entity).Value, zone.Radius, zone.Linger));
                }
                world.AddComponent(entity, zone);
            }
            foreach (var entity in expired) world.RemoveEntity(entity);

            foreach (var mover in world.Query<TopDownMovementComponent, PositionComponent>().ToList())
            {
                bool dead = world.TryGetComponent<StatsComponent>(mover, out var stats) && stats.IsDead;
                bool has = world.TryGetComponent<MovementConfusionComponent>(mover, out var confusion);
                float remaining = has ? confusion.Remaining - deltaTime : 0f;
                if (!dead)
                {
                    Vector2 center = EntityBounds.Center(world, mover, world.GetComponent<PositionComponent>(mover).Value);
                    foreach (var zone in zones)
                        if (Vector2.DistanceSquared(center, zone.Center) <= zone.Radius * zone.Radius) remaining = Math.Max(remaining, zone.Linger);
                }
                if (remaining > 0f) world.AddComponent(mover, new MovementConfusionComponent(remaining));
                else if (has) world.RemoveComponent<MovementConfusionComponent>(mover);
            }
        }
    }
}
