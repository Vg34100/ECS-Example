using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class TargetedAttackSystem
    {
        private readonly Func<World, bool> _isSuspended;
        /// <param name="isSuspended">Optional prototype gate (menus, frozen AI): no shots and no cooldown ticking while true.</param>
        public TargetedAttackSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            // Requests create entities; snapshot first so the World's live entity list is never mutated mid-enumeration.
            foreach (var entity in world.Query<TimedTargetedFireComponent, SeekTargetComponent, PositionComponent>().ToList())
            {
                // Death cleanup may occur later in the update; dead emitters must never create another request.
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                if (world.HasComponent<ActionLockComponent>(entity))
                    continue;
                var fire = world.GetComponent<TimedTargetedFireComponent>(entity);
                bool hasWindup = world.TryGetComponent<AttackWindupComponent>(entity, out var windup);
                fire.Cooldown -= deltaTime;
                Entity target = null;
                foreach (var candidate in world.GetEntities()) if (candidate.Id == world.GetComponent<SeekTargetComponent>(entity).TargetId) { target = candidate; break; }
                Vector2 source = Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Vector2 direction = Vector2.Zero;
                bool canAim = target != null && world.TryGetComponent<PositionComponent>(target, out var targetPosition)
                    && (direction = Center(world, target, targetPosition.Value) - source).LengthSquared() <= fire.Range * fire.Range
                    && direction.LengthSquared() >= .001f;
                if (canAim) direction.Normalize();

                bool shoot = false;
                if (hasWindup && windup.Duration > 0f)
                {
                    // The wind-up covers the last Duration seconds of the cooldown and tracks the target.
                    // Losing the target cancels it; the next attempt starts a full wind-up again.
                    if (!canAim) windup.Remaining = 0f;
                    else if (windup.IsWindingUp)
                    {
                        windup.Remaining -= deltaTime;
                        if (windup.Remaining <= 0f) { windup.Remaining = 0f; shoot = true; }
                    }
                    else if (fire.Cooldown <= windup.Duration) windup.Remaining = windup.Duration;
                    if (canAim) windup.AimDirection = direction;
                    world.AddComponent(entity, windup);
                }
                else shoot = canAim && fire.Cooldown <= 0f;

                if (shoot)
                {
                    // The shot belongs to the shooter's side (an entity that switched sides shoots for its new one).
                    Faction owner = world.TryGetComponent<FactionComponent>(entity, out var faction) ? faction.Value : Faction.Enemy;
                    for (int i = -fire.SpreadCount; i <= fire.SpreadCount; i++)
                    {
                        float angle = i * fire.SpreadAngle;
                        Vector2 shot = new Vector2(direction.X * MathF.Cos(angle) - direction.Y * MathF.Sin(angle), direction.X * MathF.Sin(angle) + direction.Y * MathF.Cos(angle));
                        var request = world.CreateEntity();
                        world.AddComponent(request, new PositionComponent(source.X, source.Y));
                        world.AddComponent(request, new ProjectileSpawnRequestComponent(shot, fire.Damage, fire.Speed, owner));
                    }
                    fire.Cooldown = fire.Interval;
                }
                world.AddComponent(entity, fire);
            }
        }

        private static Vector2 Center(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
            return position;
        }
    }
}
