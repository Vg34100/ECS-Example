using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Combat.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Navigation.Systems;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Resolves each <see cref="SeekTargetComponent"/> to the closest living targetable entity of its desired faction,
    /// every RetargetInterval. <see cref="SecondaryTargetComponent"/> targets only count when they are close to the
    /// seeker or hunting it (a seeker already on one keeps it a little further, so it does not flicker at the edge);
    /// when no ordinary target exists the nearest secondary one is taken.
    /// </summary>
    public class TargetSelectionSystem
    {
        /// <summary>A seeker already locked on a secondary target keeps it out to NoticeRange x this.</summary>
        public const float SecondaryKeepFactor = 1.3f;

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world)) return;
            foreach (var entity in world.Query<SeekTargetComponent, PositionComponent>())
            {
                var seek = world.GetComponent<SeekTargetComponent>(entity);
                seek.RetargetTimer -= deltaTime;
                if (seek.RetargetTimer > 0f) { world.AddComponent(entity, seek); continue; }
                seek.RetargetTimer = seek.RetargetInterval;
                int previous = seek.TargetId;
                seek.TargetId = -1;
                int fallbackId = -1;
                float bestDistance = float.MaxValue, fallbackDistance = float.MaxValue;
                Vector2 origin = world.GetComponent<PositionComponent>(entity).Value;
                foreach (var candidate in world.Query<TargetableComponent, FactionComponent, PositionComponent>())
                {
                    if (candidate.Id == entity.Id || world.GetComponent<FactionComponent>(candidate).Value != seek.DesiredFaction) continue;
                    if (world.TryGetComponent<StatsComponent>(candidate, out var stats) && stats.IsDead) continue;
                    float distance = Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value);
                    if (world.TryGetComponent<SecondaryTargetComponent>(candidate, out var secondary) &&
                        !Notices(world, entity, candidate, secondary, candidate.Id == previous))
                    {
                        if (distance < fallbackDistance) { fallbackDistance = distance; fallbackId = candidate.Id; }
                        continue;
                    }
                    if (distance < bestDistance) { bestDistance = distance; seek.TargetId = candidate.Id; }
                }
                if (seek.TargetId < 0) seek.TargetId = fallbackId;
                world.AddComponent(entity, seek);
            }
        }

        /// <summary>Does <paramref name="seeker"/> turn to this secondary target: is it hunting the seeker, or close?</summary>
        public static bool Notices(World world, Entity seeker, Entity target, SecondaryTargetComponent secondary, bool alreadyTargeted = false)
        {
            if (world.TryGetComponent<SeekTargetComponent>(target, out var hunt) && hunt.TargetId == seeker.Id) return true;
            float range = secondary.NoticeRange * (alreadyTargeted ? SecondaryKeepFactor : 1f);
            Vector2 a = EntityBounds.Center(world, seeker, world.GetComponent<PositionComponent>(seeker).Value);
            Vector2 b = EntityBounds.Center(world, target, world.GetComponent<PositionComponent>(target).Value);
            return Vector2.DistanceSquared(a, b) <= range * range;
        }
    }

    /// <summary>Resolves where a targeting entity is aiming: its override point, else its SeekTarget's center.</summary>
    public static class TargetPoint
    {
        public static bool TryResolve(World world, Entity entity, out Vector2 point)
        {
            if (world.TryGetComponent<MoveTargetOverrideComponent>(entity, out var targetOverride))
            {
                point = targetOverride.Point;
                return true;
            }
            if (world.TryGetComponent<SeekTargetComponent>(entity, out var seek) && seek.TargetId >= 0)
                return EntityBounds.TryGetCenter(world, EntityLookup.Find(world, seek.TargetId), out point);
            point = Vector2.Zero;
            return false;
        }
    }

    /// <summary>
    /// Turns chase / charge / keep-range / orbit intent into velocity. Entities with a
    /// <see cref="NavigationAgentComponent"/> route around static walls via the world's
    /// <see cref="NavigationField"/>; others move in a straight line.
    /// </summary>
    public class TargetMovementSystem
    {
        private readonly Func<World, bool> _isSuspended;

        /// <param name="isSuspended">Extra prototype rule for when enemies hold still (menus, game over). GameplayPause is always respected.</param>
        public TargetMovementSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);
            foreach (var entity in world.Query<SeekTargetComponent, PositionComponent, VelocityComponent>())
            {
                if (world.HasComponent<ActionLockComponent>(entity) ||
                    (world.TryGetComponent<StatsComponent>(entity, out var selfStats) && selfStats.IsDead))
                {
                    var stopped = world.GetComponent<VelocityComponent>(entity);
                    stopped.Value = Vector2.Zero;
                    world.AddComponent(entity, stopped);
                    continue;
                }

                if (field != null && world.HasComponent<NavigationAgentComponent>(entity))
                    MoveNavigated(world, entity, field);
                else
                    MoveDirect(world, entity);
            }
        }

        private static void MoveNavigated(World world, Entity entity, NavigationField field)
        {
            if (!TargetPoint.TryResolve(world, entity, out Vector2 target)) return;
            Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
            float radius = EntityBounds.Radius(world, entity);
            var velocity = world.GetComponent<VelocityComponent>(entity);
            Vector2 offset = target - self;
            float distance = offset.Length();

            if (world.TryGetComponent<ChaseTargetComponent>(entity, out var chase))
            {
                velocity.Value = distance > chase.StopDistance
                    ? field.SteerToward(self, target, velocity.Value, radius) * chase.Speed
                    : Vector2.Zero;
            }
            else if (world.TryGetComponent<ChargeAtTargetComponent>(entity, out var charge))
            {
                float speed = distance <= charge.TriggerDistance ? charge.ChargeSpeed : charge.CruiseSpeed;
                velocity.Value = field.SteerToward(self, target, velocity.Value, radius) * speed;
            }
            else if (world.TryGetComponent<MaintainRangeComponent>(entity, out var range))
            {
                Vector2 direction;
                if (world.TryGetComponent<FiringPositionComponent>(entity, out var firing) && firing.HasSpot)
                {
                    // A chosen firing spot (FiringPositionSystem): walk there round the walls, then hold it.
                    direction = FiringPositionSystem.Steer(field, self, radius, target, velocity.Value, range, ref firing);
                    world.AddComponent(entity, firing);
                }
                else if (!field.HasLineOfSight(self, target) || distance > range.PreferredDistance + range.Tolerance)
                    direction = field.SteerToward(self, target, velocity.Value, radius);              // close in / flank for sight
                else if (distance < range.PreferredDistance - range.Tolerance)
                    direction = field.AvoidWalls(self, -SafeNormalize(offset), radius, target);       // back off
                else if (range.StrafeInRange)
                {
                    Vector2 toTarget = SafeNormalize(offset);
                    direction = field.AvoidWalls(self, new Vector2(-toTarget.Y, toTarget.X), radius, target);
                }
                else
                    direction = Vector2.Zero;
                velocity.Value = direction * range.Speed;
            }
            else if (world.TryGetComponent<OrbitTargetComponent>(entity, out var orbit))
            {
                Vector2 direction;
                if (!field.HasLineOfSight(self, target))
                    direction = field.SteerToward(self, target, velocity.Value, radius);
                else
                {
                    Vector2 toTarget = SafeNormalize(offset);
                    Vector2 tangent = new Vector2(-toTarget.Y, toTarget.X) * orbit.Direction;
                    float correction = MathHelper.Clamp((distance - orbit.PreferredDistance) / Math.Max(1f, orbit.PreferredDistance), -.55f, .55f);
                    direction = field.AvoidWalls(self, SafeNormalize(tangent + toTarget * correction), radius, target);
                }
                velocity.Value = direction * orbit.Speed;
            }
            else
            {
                return;
            }
            world.AddComponent(entity, velocity);
        }

        private static void MoveDirect(World world, Entity entity)
        {
            var seek = world.GetComponent<SeekTargetComponent>(entity);
            Entity target = EntityLookup.Find(world, seek.TargetId);
            if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition)) return;
            Vector2 offset = targetPosition.Value - world.GetComponent<PositionComponent>(entity).Value;
            if (offset.LengthSquared() < .001f) return;
            Vector2 direction = Vector2.Normalize(offset);
            if (world.TryGetComponent<SteeringCadenceComponent>(entity, out var cadence))
            {
                // TargetMovementSystem is intentionally frame-step based in the shared
                // core.  A small fixed cadence keeps steering irregular without
                // changing its public system contract.
                cadence.Remaining -= 1f / 60f;
                if (cadence.Remaining <= 0f || cadence.HeldDirection.LengthSquared() < .001f)
                {
                    cadence.HeldDirection = direction;
                    cadence.Remaining = cadence.Interval;
                }
                direction = cadence.HeldDirection;
                world.AddComponent(entity, cadence);
            }
            var velocity = world.GetComponent<VelocityComponent>(entity);
            if (world.TryGetComponent<ChaseTargetComponent>(entity, out var chase))
                velocity.Value = offset.Length() > chase.StopDistance ? direction * chase.Speed : Vector2.Zero;
            else if (world.TryGetComponent<ChargeAtTargetComponent>(entity, out var charge))
                velocity.Value = direction * (offset.Length() <= charge.TriggerDistance ? charge.ChargeSpeed : charge.CruiseSpeed);
            else if (world.TryGetComponent<MaintainRangeComponent>(entity, out var range))
            {
                float distance = offset.Length();
                velocity.Value = distance > range.PreferredDistance + range.Tolerance ? direction * range.Speed :
                    distance < range.PreferredDistance - range.Tolerance ? -direction * range.Speed : Vector2.Zero;
            }
            else if (world.TryGetComponent<OrbitTargetComponent>(entity, out var orbit))
            {
                float distance = offset.Length();
                Vector2 tangent = new Vector2(-direction.Y, direction.X) * orbit.Direction;
                float correction = MathHelper.Clamp((distance - orbit.PreferredDistance) / Math.Max(1f, orbit.PreferredDistance), -.55f, .55f);
                velocity.Value = Vector2.Normalize(tangent + direction * correction) * orbit.Speed;
            }
            world.AddComponent(entity, velocity);
        }

        private static Vector2 SafeNormalize(Vector2 v) => v.LengthSquared() > .0001f ? Vector2.Normalize(v) : Vector2.UnitX;
    }

    public class FollowEntitySystem
    {
        public void Update(World world)
        {
            if (GameplayPause.IsActive(world)) return;
            var remove = new System.Collections.Generic.List<Entity>();
            foreach (var entity in world.Query<FollowEntityComponent, PositionComponent, VelocityComponent>())
            {
                var follow = world.GetComponent<FollowEntityComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                { velocity.Value = Vector2.Zero; world.AddComponent(entity, velocity); continue; }
                Entity leader = EntityLookup.Find(world, follow.LeaderId);
                if (leader == null || !world.TryGetComponent<PositionComponent>(leader, out var leaderPosition))
                {
                    if (follow.DespawnWhenLeaderMissing) { remove.Add(entity); continue; }
                    velocity.Value = Vector2.Zero; world.AddComponent(entity, velocity); continue;
                }
                Vector2 offset = leaderPosition.Value - world.GetComponent<PositionComponent>(entity).Value;
                velocity.Value = offset.LengthSquared() > follow.DesiredDistance * follow.DesiredDistance
                    ? Vector2.Normalize(offset) * follow.Speed : Vector2.Zero;
                world.AddComponent(entity, velocity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

    }

    /// <summary>Updates parent-relative orbital children and removes them when their parent no longer exists.</summary>
    public class OrbitEntitySystem
    {
        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world)) return;
            var remove = new System.Collections.Generic.List<Entity>();
            foreach (var entity in world.Query<OrbitEntityComponent, PositionComponent>())
            {
                var orbit = world.GetComponent<OrbitEntityComponent>(entity);
                Entity centerEntity = EntityLookup.Find(world, orbit.CenterEntityId);
                if (centerEntity == null || !world.TryGetComponent<PositionComponent>(centerEntity, out var center) ||
                    (world.TryGetComponent<StatsComponent>(centerEntity, out var stats) && stats.IsDead))
                { remove.Add(entity); continue; }
                orbit.Angle += orbit.AngularSpeed * deltaTime;
                var position = world.GetComponent<PositionComponent>(entity);
                position.Value = center.Value + orbit.CenterOffset + new Vector2(MathF.Cos(orbit.Angle), MathF.Sin(orbit.Angle)) * orbit.Radius + orbit.LocalOffset;
                world.AddComponent(entity, position);
                world.AddComponent(entity, orbit);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

    }
}
