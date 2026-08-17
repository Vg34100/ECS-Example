using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Systems
{
    public class TargetSelectionSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world)) return;
            foreach (var entity in world.Query<SeekTargetComponent, PositionComponent>())
            {
                var seek = world.GetComponent<SeekTargetComponent>(entity);
                seek.RetargetTimer -= deltaTime;
                if (seek.RetargetTimer > 0f) { world.AddComponent(entity, seek); continue; }
                seek.RetargetTimer = seek.RetargetInterval;
                seek.TargetId = -1;
                float bestDistance = float.MaxValue;
                Vector2 origin = world.GetComponent<PositionComponent>(entity).Value;
                foreach (var candidate in world.Query<TargetableComponent, FactionComponent, PositionComponent>())
                {
                    if (candidate.Id == entity.Id || world.GetComponent<FactionComponent>(candidate).Value != seek.DesiredFaction) continue;
                    if (world.TryGetComponent<StatsComponent>(candidate, out var stats) && stats.IsDead) continue;
                    float distance = Vector2.DistanceSquared(origin, world.GetComponent<PositionComponent>(candidate).Value);
                    if (distance < bestDistance) { bestDistance = distance; seek.TargetId = candidate.Id; }
                }
                world.AddComponent(entity, seek);
            }
        }
    }

    public class TargetMovementSystem
    {
        public void Update(World world)
        {
            if (GameplayPause.IsActive(world)) return;
            foreach (var entity in world.Query<SeekTargetComponent, PositionComponent, VelocityComponent>())
            {
                if (world.TryGetComponent<ArenaFrozenComponent>(entity, out var frozen) && frozen.Remaining > 0f)
                {
                    var stopped = world.GetComponent<VelocityComponent>(entity); stopped.Value = Vector2.Zero; world.AddComponent(entity, stopped); continue;
                }
                if (world.TryGetComponent<StatsComponent>(entity, out var selfStats) && selfStats.IsDead)
                {
                    var stopped = world.GetComponent<VelocityComponent>(entity);
                    stopped.Value = Vector2.Zero;
                    world.AddComponent(entity, stopped);
                    continue;
                }
                var seek = world.GetComponent<SeekTargetComponent>(entity);
                Entity target = EntityLookup.Find(world, seek.TargetId);
                if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition)) continue;
                Vector2 offset = targetPosition.Value - world.GetComponent<PositionComponent>(entity).Value;
                if (offset.LengthSquared() < .001f) continue;
                Vector2 direction = Vector2.Normalize(offset);
                if (world.TryGetComponent<ArenaSteeringCadenceComponent>(entity, out var cadence))
                {
                    // TargetMovementSystem is intentionally frame-step based in the shared
                    // core.  A small fixed cadence keeps arena steering irregular without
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
        }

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
