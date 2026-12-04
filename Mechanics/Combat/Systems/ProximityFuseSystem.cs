using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Runs after movement: an armed fuse pins the entity in place; detonation emits projectile requests.</summary>
    public class ProximityFuseSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public ProximityFuseSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);

            // Detonation creates request entities: snapshot first.
            foreach (var entity in world.Query<ProximityFuseComponent, PositionComponent, VelocityComponent>().ToList())
            {
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;

                var fuse = world.GetComponent<ProximityFuseComponent>(entity);
                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);

                if (!fuse.Armed && TargetPoint.TryResolve(world, entity, out Vector2 target) &&
                    Vector2.Distance(self, target) < fuse.TriggerRange &&
                    (!fuse.RequiresLineOfSight || field == null || field.HasLineOfSight(self, target)))
                {
                    fuse.Armed = true;
                    fuse.Remaining = fuse.FuseDuration;
                }

                if (fuse.Armed)
                {
                    fuse.Remaining -= deltaTime;
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);

                    if (fuse.Remaining <= 0f)
                    {
                        Faction owner = world.TryGetComponent<FactionComponent>(entity, out var faction) ? faction.Value : Faction.Enemy;
                        for (int i = 0; i < fuse.BurstCount; i++)
                        {
                            float angle = i * MathF.Tau / fuse.BurstCount;
                            var request = world.CreateEntity();
                            world.AddComponent(request, new PositionComponent(self.X, self.Y));
                            world.AddComponent(request, new ProjectileSpawnRequestComponent(
                                new Vector2(MathF.Cos(angle), MathF.Sin(angle)), fuse.BurstDamage, fuse.BurstSpeed, owner, fuse.BurstLifetime));
                        }
                        if (world.HasComponent<StatsComponent>(entity))
                        {
                            stats.Health = 0f;
                            stats.IsDead = true;
                            world.AddComponent(entity, stats);
                            world.AddComponent(entity, new SelfDestructedComponent());
                        }
                    }
                }

                world.AddComponent(entity, fuse);
            }
        }
    }
}
