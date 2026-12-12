using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Drives <see cref="EscortAllyComponent"/> entities: keeps a ward (re-picking when it dies) and steers to the
    /// guard spot behind it. Navigation agents route around walls. Writes velocity only; collision moves the body.
    /// </summary>
    public class EscortAllySystem
    {
        private const float ArriveRadius = 6f;
        private const float SlowRadius = 48f;
        private const float FallbackTolerance = 24f;
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Entity, bool> _canGuard;

        /// <param name="isSuspended">Extra prototype rule for when enemies hold still. GameplayPause is always respected.</param>
        /// <param name="canGuard">Optional prototype rule for which allies are worth guarding (e.g. not hazards or bosses).</param>
        public EscortAllySystem(Func<World, bool> isSuspended = null, Func<World, Entity, bool> canGuard = null)
        { _isSuspended = isSuspended; _canGuard = canGuard; }

        public void Update(World world)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);
            foreach (var entity in world.Query<EscortAllyComponent, PositionComponent, VelocityComponent>())
            {
                var velocity = world.GetComponent<VelocityComponent>(entity);
                if (world.HasComponent<ActionLockComponent>(entity) ||
                    (world.TryGetComponent<StatsComponent>(entity, out var selfStats) && selfStats.IsDead))
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }

                var escort = world.GetComponent<EscortAllyComponent>(entity);
                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Entity ward = EntityLookup.Find(world, escort.AllyId);
                if (!IsWard(world, entity, ward, escort.AllyFaction))
                    ward = FindNearestWard(world, entity, self, escort.AllyFaction);
                int wardId = ward?.Id ?? -1;
                if (wardId != escort.AllyId) { escort.AllyId = wardId; world.AddComponent(entity, escort); }

                bool hasThreat = TargetPoint.TryResolve(world, entity, out Vector2 threat);
                Vector2 desired;
                if (ward != null)
                {
                    Vector2 anchor = escort.Mode == EscortMode.Group ? GroupCentre(world, entity, ward, escort) : CenterOf(world, ward);
                    Vector2 away = hasThreat ? anchor - threat : self - anchor;
                    if (away.LengthSquared() < .01f) away = self - anchor;
                    // Behind the ward (away from the threat), or in front of it as a bodyguard.
                    desired = anchor + SafeNormalize(away) * (escort.GuardInFront && hasThreat ? -escort.Distance : escort.Distance);
                }
                else if (hasThreat)
                {
                    // No one left to guard: hold a wary distance instead of becoming a chaser.
                    Vector2 fromThreat = self - threat;
                    float distance = fromThreat.Length();
                    if (Math.Abs(distance - escort.FallbackDistance) <= FallbackTolerance)
                    {
                        Vector2 n = SafeNormalize(fromThreat);
                        desired = self + new Vector2(-n.Y, n.X) * SlowRadius; // drift sideways while in band
                    }
                    else
                        desired = threat + SafeNormalize(fromThreat) * escort.FallbackDistance;
                }
                else
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }

                velocity.Value = Steer(world, entity, field, self, desired, velocity.Value) * escort.Speed;
                world.AddComponent(entity, velocity);
            }
        }

        /// <summary>A living ally of the faction that is not the escort itself and not another escort (support units guard fighters).</summary>
        public static bool IsEligibleWard(World world, Entity escort, Entity candidate, Faction allyFaction) =>
            candidate != null && candidate.Id != escort.Id &&
            world.TryGetComponent<FactionComponent>(candidate, out var faction) && faction.Value == allyFaction &&
            world.TryGetComponent<StatsComponent>(candidate, out var stats) && !stats.IsDead &&
            world.HasComponent<PositionComponent>(candidate) &&
            !world.HasComponent<EscortAllyComponent>(candidate);

        private bool IsWard(World world, Entity escort, Entity candidate, Faction allyFaction) =>
            IsEligibleWard(world, escort, candidate, allyFaction) && (_canGuard?.Invoke(world, candidate) ?? true);

        private Entity FindNearestWard(World world, Entity escort, Vector2 self, Faction allyFaction)
        {
            Entity best = null;
            float bestDistance = float.MaxValue;
            foreach (var candidate in world.Query<FactionComponent, StatsComponent, PositionComponent>())
            {
                if (!IsWard(world, escort, candidate, allyFaction)) continue;
                float distance = Vector2.DistanceSquared(self, CenterOf(world, candidate));
                if (distance < bestDistance) { bestDistance = distance; best = candidate; }
            }
            return best;
        }

        private Vector2 GroupCentre(World world, Entity escort, Entity ward, EscortAllyComponent data)
        {
            Vector2 wardCenter = CenterOf(world, ward);
            Vector2 sum = Vector2.Zero;
            int count = 0;
            foreach (var candidate in world.Query<FactionComponent, StatsComponent, PositionComponent>())
            {
                if (!IsWard(world, escort, candidate, data.AllyFaction)) continue;
                Vector2 center = CenterOf(world, candidate);
                if (Vector2.DistanceSquared(center, wardCenter) > data.GroupRadius * data.GroupRadius) continue;
                sum += center;
                count++;
            }
            return count > 0 ? sum / count : wardCenter;
        }

        private static Vector2 Steer(World world, Entity entity, NavigationField field, Vector2 self, Vector2 desired, Vector2 currentVelocity)
        {
            Vector2 offset = desired - self;
            float distance = offset.Length();
            if (distance < ArriveRadius) return Vector2.Zero;
            float throttle = Math.Min(1f, distance / SlowRadius);
            Vector2 direction = offset / distance;
            if (field != null && world.HasComponent<NavigationAgentComponent>(entity))
            {
                float radius = EntityBounds.Radius(world, entity);
                direction = field.HasLineOfSight(self, desired)
                    ? field.AvoidWalls(self, direction, radius, desired)
                    : field.SteerToward(self, desired, currentVelocity, radius);
            }
            return direction * throttle;
        }

        private static Vector2 CenterOf(World world, Entity entity) =>
            EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);

        private static Vector2 SafeNormalize(Vector2 v) => v.LengthSquared() > .0001f ? Vector2.Normalize(v) : Vector2.UnitX;
    }
}
