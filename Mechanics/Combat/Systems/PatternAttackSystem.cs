using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Reusable projectile-pattern behavior; rendering is delegated through spawn requests.</summary>
    public class PatternAttackSystem
    {
        private readonly Func<World, bool> _isSuspended;
        /// <param name="isSuspended">Optional prototype gate (menus, frozen AI): no shots and no cooldown ticking while true.</param>
        public PatternAttackSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<TimedRadialFireComponent, PositionComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                var fire = world.GetComponent<TimedRadialFireComponent>(entity);
                fire.Cooldown -= deltaTime;
                if (fire.Cooldown <= 0f) { Emit(world, world.GetComponent<PositionComponent>(entity).Value + fire.OriginOffset, fire.ProjectileCount, fire.Damage, fire.Speed, fire.OwnerFaction); fire.Cooldown = fire.Interval; }
                world.AddComponent(entity, fire);
            }

            var detonated = new List<Entity>();
            foreach (var entity in world.Query<ProximityDetonationComponent, SeekTargetComponent, PositionComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                var detonation = world.GetComponent<ProximityDetonationComponent>(entity);
                Entity target = EntityLookup.Find(world, world.GetComponent<SeekTargetComponent>(entity).TargetId);
                if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition)) continue;
                Vector2 origin = world.GetComponent<PositionComponent>(entity).Value + detonation.OriginOffset;
                if (Vector2.DistanceSquared(origin, targetPosition.Value) > detonation.TriggerDistance * detonation.TriggerDistance) continue;
                Emit(world, origin, detonation.ProjectileCount, detonation.Damage, detonation.Speed, detonation.OwnerFaction);
                detonated.Add(entity);
            }
            foreach (var entity in detonated)
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats)) { stats.Health = 0f; stats.IsDead = true; world.AddComponent(entity, stats); }
            }
        }

        private static void Emit(World world, Vector2 origin, int count, float damage, float speed, Faction faction)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.Tau / count;
                var request = world.CreateEntity();
                world.AddComponent(request, new PositionComponent(origin.X, origin.Y));
                world.AddComponent(request, new ProjectileSpawnRequestComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), damage, speed, faction));
            }
        }
    }
}
