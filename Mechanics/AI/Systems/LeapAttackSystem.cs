using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Runs after TargetMovementSystem: overrides velocity during wind-up (hold still) and the leap
    /// (straight line), and applies the close-range speed boost while cruising.
    /// </summary>
    public class LeapAttackSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public LeapAttackSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);

            foreach (var entity in world.Query<LeapAttackComponent, PositionComponent, VelocityComponent>())
            {
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                if (!TargetPoint.TryResolve(world, entity, out Vector2 target)) continue;

                var leap = world.GetComponent<LeapAttackComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Vector2 offset = target - self;
                float distance = offset.Length();
                bool hasSight = field == null || field.HasLineOfSight(self, target);

                leap.Cooldown = Math.Max(0f, leap.Cooldown - deltaTime);
                if (leap.IsWindingUp)
                {
                    leap.WindupRemaining -= deltaTime;
                    velocity.Value = Vector2.Zero;
                    if (leap.WindupRemaining <= 0f) leap.LeapRemaining = leap.LeapDuration;
                }
                else if (leap.IsLeaping)
                {
                    leap.LeapRemaining -= deltaTime;
                    velocity.Value = leap.Direction * leap.LeapSpeed;
                }
                else if (leap.Cooldown <= 0f && hasSight && distance < leap.TriggerRange && distance > leap.MinRange)
                {
                    leap.Direction = distance > .01f ? offset / distance : Vector2.UnitX;
                    leap.WindupRemaining = leap.WindupDuration;
                    leap.Cooldown = leap.Interval;
                    velocity.Value = Vector2.Zero;
                }
                else if (leap.CloseBoostMultiplier != 1f && hasSight && distance < leap.CloseBoostRange)
                {
                    velocity.Value *= leap.CloseBoostMultiplier;
                }

                world.AddComponent(entity, leap);
                world.AddComponent(entity, velocity);
            }
        }
    }
}
