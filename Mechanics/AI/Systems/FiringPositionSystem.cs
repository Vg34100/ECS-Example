using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Chooses firing spots for <see cref="FiringPositionComponent"/> shooters (see there). Runs before
    /// <see cref="TargetMovementSystem"/>, which walks them to the spot and holds it. The target is whatever the shooter
    /// keeps range from (<see cref="TargetPoint"/>: its override point, else its SeekTarget).
    /// </summary>
    public class FiringPositionSystem
    {
        /// <summary>Candidate directions round the target per ring.</summary>
        public const int Angles = 32;
        /// <summary>Rings tried, as fractions of the preferred distance. Never much closer than the keep range: a shooter is not a rusher (and in Story, standing on an objective drains it).</summary>
        public static readonly float[] RingFactors = { 1f, .88f, 1.1f, .78f };
        /// <summary>How far the target may move off the spot's ring (past the keep-range tolerance) before the spot is re-picked.</summary>
        public const float DriftAllowance = 40f;
        /// <summary>Extra cost per other shooter whose spot is this close (bodies x2 + this).</summary>
        public const float CrowdGap = 36f, CrowdCost = 800f;
        /// <summary>Keeping the spot you have is worth this much distance (no flip-flopping between equal spots).</summary>
        public const float KeepBonus = 60f;
        /// <summary>
        /// A shooter never walks closer to its target than this fraction of the preferred distance, even when the shortest
        /// route to its spot cuts past the target (in Story the target is often an objective that drains when stood on).
        /// </summary>
        public const float KeepOutFactor = .72f;
        /// <summary>Extra cost for a spot whose straight path from here crosses the keep-out circle (it means walking round).</summary>
        public const float CrossCost = 260f;

        private readonly Func<World, bool> _isSuspended;
        public FiringPositionSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);
            bool walls = field != null && field.Walls.Count > 0;
            var agents = world.Query<FiringPositionComponent, MaintainRangeComponent, PositionComponent>().ToList();
            if (agents.Count == 0) return;

            var taken = new Dictionary<int, Vector2>();
            foreach (var a in agents)
            {
                var held = world.GetComponent<FiringPositionComponent>(a);
                if (held.HasSpot) taken[a.Id] = held.Spot;
            }

            foreach (var entity in agents)
            {
                var fp = world.GetComponent<FiringPositionComponent>(entity);
                bool dead = world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead;
                if (!walls || dead || !world.HasComponent<NavigationAgentComponent>(entity) || world.HasComponent<ActionLockComponent>(entity) ||
                    !TargetPoint.TryResolve(world, entity, out Vector2 target))
                {
                    if (fp.HasSpot) { fp.HasSpot = false; fp.Holding = false; world.AddComponent(entity, fp); taken.Remove(entity.Id); }
                    continue;
                }

                var range = world.GetComponent<MaintainRangeComponent>(entity);
                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float radius = EntityBounds.Radius(world, entity);
                fp.Timer -= deltaTime;
                bool repick = !fp.HasSpot || fp.Timer <= 0f || !field.HasLineOfSight(fp.Spot, target) ||
                              MathF.Abs(Vector2.Distance(fp.Spot, target) - range.PreferredDistance) > range.Tolerance + DriftAllowance;
                if (repick)
                {
                    // Spread re-picks over time so a group never re-plans on the same frame.
                    fp.Timer = fp.RepickInterval * (.85f + .3f * Hash01(entity.Id));
                    if (TryPick(field, self, radius, target, range, fp, entity.Id, taken, out Vector2 spot))
                    {
                        if (!fp.HasSpot || Vector2.Distance(spot, fp.Spot) > fp.ArriveRadius) fp.Holding = false;
                        fp.Spot = spot;
                        fp.HasSpot = true;
                        taken[entity.Id] = spot;
                    }
                    else
                    {
                        fp.HasSpot = false; fp.Holding = false;
                        taken.Remove(entity.Id);
                    }
                }
                if (fp.HasSpot)
                {
                    float d = Vector2.Distance(self, fp.Spot);
                    if (d <= fp.ArriveRadius) fp.Holding = true;
                    else if (d > fp.LeashRadius + 8f) fp.Holding = false;
                }
                world.AddComponent(entity, fp);
            }
        }

        /// <summary>
        /// The best spot for a shooter at <paramref name="self"/>: near the preferred distance from <paramref name="target"/>,
        /// in sight of it, clear of walls, not on another shooter's spot, and close to where it is now (a spot it cannot see
        /// from here costs a detour). False when no candidate can see the target.
        /// </summary>
        public static bool TryPick(NavigationField field, Vector2 self, float radius, Vector2 target, MaintainRangeComponent range,
            FiringPositionComponent current, int selfId, IReadOnlyDictionary<int, Vector2> taken, out Vector2 spot)
        {
            spot = Vector2.Zero;
            float best = float.MaxValue;
            float need = radius + current.WallClearance;
            float step = MathF.Tau / Angles;
            float offset = Hash01(selfId) * step;

            if (current.HasSpot && Valid(field, current.Spot, target, need))
                Consider(current.Spot, -KeepBonus, ref best, ref spot);

            foreach (float factor in RingFactors)
            {
                float ring = range.PreferredDistance * factor;
                if (ring < radius * 2f) continue;
                for (int i = 0; i < Angles; i++)
                {
                    float angle = offset + i * step;
                    var c = target + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ring;
                    if (!Valid(field, c, target, need)) continue;
                    Consider(c, 0f, ref best, ref spot);
                }
            }
            return best < float.MaxValue;

            void Consider(Vector2 c, float bonus, ref float bestScore, ref Vector2 bestSpot)
            {
                float travel = Vector2.Distance(self, c);
                float score = travel + bonus;
                if (!field.HasLineOfSight(self, c)) score += travel * .6f + 80f;
                if (SegmentDistance(self, c, target) < range.PreferredDistance * KeepOutFactor) score += CrossCost;
                score += MathF.Abs(Vector2.Distance(c, target) - range.PreferredDistance) * .8f;
                if (taken != null)
                    foreach (var other in taken)
                        if (other.Key != selfId && Vector2.DistanceSquared(other.Value, c) < (radius * 2f + CrowdGap) * (radius * 2f + CrowdGap))
                            score += CrowdCost;
                if (score < bestScore) { bestScore = score; bestSpot = c; }
            }
        }

        private static bool Valid(NavigationField field, Vector2 c, Vector2 target, float clearance) =>
            field.ClearanceAt(c) >= clearance && field.HasLineOfSight(c, target);

        /// <summary>
        /// Movement while a spot is held (called by <see cref="TargetMovementSystem"/>): walk to the spot round the walls;
        /// once there, strafe round the target inside the leash, turning back at the leash, a wall or where sight would be
        /// lost (never pushing into a wall). Returns a unit direction or zero.
        /// </summary>
        public static Vector2 Steer(NavigationField field, Vector2 self, float radius, Vector2 target, Vector2 velocity, MaintainRangeComponent range, ref FiringPositionComponent fp)
        {
            Vector2 direction = SteerRaw(field, self, radius, target, velocity, range, ref fp);
            return KeepOut(field, self, radius, target, direction, range.PreferredDistance * KeepOutFactor, fp.Spot);
        }

        /// <summary>
        /// Takes the inward part out of <paramref name="direction"/> while inside the keep-out circle round the target (the
        /// shooter slides round it instead) and adds a push back out, scaled by how deep it is.
        /// </summary>
        public static Vector2 KeepOut(NavigationField field, Vector2 self, float radius, Vector2 target, Vector2 direction, float keepOut, Vector2 goal)
        {
            Vector2 toTarget = target - self;
            float d = toTarget.Length();
            if (d >= keepOut || d < .001f) return direction;
            Vector2 n = toTarget / d;
            float inward = Vector2.Dot(direction, n);
            Vector2 slide = inward > 0f ? direction - n * inward : direction;
            if (slide.LengthSquared() < .04f)
            {
                var tangent = new Vector2(-n.Y, n.X);
                if (Vector2.Dot(tangent, goal - self) < 0f) tangent = -tangent;
                slide = tangent;
            }
            slide -= n * ((keepOut - d) / keepOut * 1.5f);
            if (slide.LengthSquared() < .0001f) return direction;
            return field.AvoidWalls(self, Vector2.Normalize(slide), radius, goal);
        }

        private static float SegmentDistance(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float len = ab.LengthSquared();
            float t = len < .0001f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / len, 0f, 1f);
            return Vector2.Distance(a + ab * t, p);
        }

        private static Vector2 SteerRaw(NavigationField field, Vector2 self, float radius, Vector2 target, Vector2 velocity, MaintainRangeComponent range, ref FiringPositionComponent fp)
        {
            if (!fp.Holding) return field.SteerToward(self, fp.Spot, velocity, radius);
            Vector2 toSpot = fp.Spot - self;
            if (!range.StrafeInRange)
                return toSpot.LengthSquared() > 16f ? field.AvoidWalls(self, Vector2.Normalize(toSpot), radius, fp.Spot) : Vector2.Zero;
            Vector2 toTarget = target - self;
            toTarget = toTarget.LengthSquared() > .0001f ? Vector2.Normalize(toTarget) : Vector2.UnitX;
            if (fp.StrafeSign == 0f) fp.StrafeSign = 1f;
            Vector2 tangent = new Vector2(-toTarget.Y, toTarget.X) * fp.StrafeSign;
            const float lookAhead = 18f;
            if (StrafeOk(field, self + tangent * lookAhead, radius, target, fp)) return tangent;
            fp.StrafeSign = -fp.StrafeSign;
            tangent = -tangent;
            if (StrafeOk(field, self + tangent * lookAhead, radius, target, fp)) return tangent;
            return toSpot.LengthSquared() > 16f ? Vector2.Normalize(toSpot) : Vector2.Zero;
        }

        private static bool StrafeOk(NavigationField field, Vector2 p, float radius, Vector2 target, FiringPositionComponent fp) =>
            Vector2.Distance(p, fp.Spot) <= fp.LeashRadius && field.ClearanceAt(p) >= radius + 4f && field.HasLineOfSight(p, target);

        private static float Hash01(int id)
        {
            uint h = (uint)id * 2654435761u;
            return (h >> 8) / 16777216f;
        }
    }
}
