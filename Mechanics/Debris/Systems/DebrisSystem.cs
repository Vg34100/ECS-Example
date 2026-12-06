using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Debris.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Debris.Systems
{
    /// <summary>
    /// Debris segments: ages them (removed at the end of their lifetime), lets them settle, stops the shots the prototype
    /// lists when a shot's path this frame crosses one, and publishes settled ones to navigation as
    /// <see cref="NavigationObstacleComponent"/> boxes. <see cref="Spawn"/> keeps at most a cap of segments (oldest go
    /// first). What blocks and what a block or a break looks like are the prototype's callbacks.
    /// </summary>
    public class DebrisSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, IEnumerable<Entity>> _blockable;
        private readonly Action<World, Entity, Entity, Vector2> _onBlocked;
        private readonly Action<World, Entity> _onBroken;

        /// <param name="isSuspended">True while gameplay is paused.</param>
        /// <param name="blockable">Shots that debris stops (e.g. hostile projectiles only).</param>
        /// <param name="onBlocked">(world, shot, segment, point): the shot hit the segment. The callback removes the shot.</param>
        /// <param name="onBroken">(world, segment): a breakable segment used its last hit (called before it is removed).</param>
        public DebrisSystem(Func<World, bool> isSuspended, Func<World, IEnumerable<Entity>> blockable,
            Action<World, Entity, Entity, Vector2> onBlocked, Action<World, Entity> onBroken = null)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _blockable = blockable ?? (_ => Enumerable.Empty<Entity>());
            _onBlocked = onBlocked;
            _onBroken = onBroken;
        }

        /// <summary>
        /// Adds a segment, then removes the oldest ones beyond <paramref name="cap"/> (0 = no cap). Returns the new entity.
        /// </summary>
        public static Entity Spawn(World world, DebrisSegmentComponent segment, int cap)
        {
            if (segment.Velocity.LengthSquared() > 1f || MathF.Abs(segment.Spin) > .01f) segment.Settled = false;
            var entity = world.CreateEntity();
            world.AddComponent(entity, segment);
            if (segment.Settled) world.AddComponent(entity, new NavigationObstacleComponent(ObstacleBounds(segment)));
            EnforceCap(world, cap);
            return entity;
        }

        /// <summary>Removes the oldest segments (lowest entity id) until at most <paramref name="cap"/> remain.</summary>
        public static int EnforceCap(World world, int cap)
        {
            if (cap <= 0) return 0;
            var all = world.Query<DebrisSegmentComponent>().ToList();
            int extra = all.Count - cap;
            if (extra <= 0) return 0;
            foreach (var old in all.OrderBy(e => e.Id).Take(extra).ToList()) world.RemoveEntity(old);
            return extra;
        }

        public static int Count(World world) => world.Query<DebrisSegmentComponent>().Count();

        public static void Clear(World world)
        {
            foreach (var entity in world.Query<DebrisSegmentComponent>().ToList()) world.RemoveEntity(entity);
        }

        /// <summary>The box navigation routes around: the segment's bounds grown by its thickness (at least 3 px each side).</summary>
        public static Rectangle ObstacleBounds(DebrisSegmentComponent segment)
        {
            float pad = Math.Max(3f, segment.HalfThickness);
            float left = MathF.Min(segment.A.X, segment.B.X) - pad, right = MathF.Max(segment.A.X, segment.B.X) + pad;
            float top = MathF.Min(segment.A.Y, segment.B.Y) - pad, bottom = MathF.Max(segment.A.Y, segment.B.Y) + pad;
            int x = (int)MathF.Floor(left), y = (int)MathF.Floor(top);
            return new Rectangle(x, y, (int)MathF.Ceiling(right) - x, (int)MathF.Ceiling(bottom) - y);
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            var segments = world.Query<DebrisSegmentComponent>().ToList();
            if (segments.Count == 0) return;
            var live = new List<Entity>(segments.Count);
            foreach (var entity in segments)
            {
                var segment = world.GetComponent<DebrisSegmentComponent>(entity);
                segment.Age += deltaTime;
                if (segment.Age >= segment.Lifetime) { world.RemoveEntity(entity); continue; }
                if (!segment.Settled) Settle(world, entity, ref segment, deltaTime);
                world.AddComponent(entity, segment);
                live.Add(entity);
            }
            if (live.Count == 0) return;

            foreach (var shot in _blockable(world).ToList())
            {
                if (!world.TryGetComponent<PositionComponent>(shot, out var position)) continue;
                Vector2 now = EntityBounds.Center(world, shot, position.Value);
                Vector2 previous = world.TryGetComponent<VelocityComponent>(shot, out var velocity) ? now - velocity.Value * deltaTime : now;
                float radius = EntityBounds.Radius(world, shot, 3f);
                Entity hit = null;
                Vector2 hitPoint = Vector2.Zero;
                float best = float.MaxValue;
                foreach (var entity in live)
                {
                    if (!world.TryGetComponent<DebrisSegmentComponent>(entity, out var segment)) continue;
                    float distance = SegmentMath.SegmentDistance(previous, now, segment.A, segment.B, out var onSegment);
                    if (distance > radius + segment.HalfThickness) continue;
                    // First along the shot's path: the segment point nearest where the shot came from.
                    float along = Vector2.DistanceSquared(previous, onSegment);
                    if (along < best) { best = along; hit = entity; hitPoint = onSegment; }
                }
                if (hit == null) continue;
                _onBlocked?.Invoke(world, shot, hit, hitPoint);
                var struck = world.GetComponent<DebrisSegmentComponent>(hit);
                if (struck.Unbreakable) continue;
                struck.HitsLeft--;
                world.AddComponent(hit, struck);
                if (struck.HitsLeft > 0) continue;
                _onBroken?.Invoke(world, hit);
                live.Remove(hit);
                world.RemoveEntity(hit);
            }
        }

        /// <summary>Flies and spins the segment, slowing down; once nearly still it settles and becomes a navigation obstacle.</summary>
        private static void Settle(World world, Entity entity, ref DebrisSegmentComponent segment, float deltaTime)
        {
            Vector2 mid = segment.Midpoint + segment.Velocity * deltaTime;
            Vector2 half = (segment.B - segment.A) * .5f;
            if (MathF.Abs(segment.Spin) > 0f)
            {
                float angle = segment.Spin * deltaTime;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                half = new Vector2(half.X * cos - half.Y * sin, half.X * sin + half.Y * cos);
            }
            segment.A = mid - half;
            segment.B = mid + half;
            float damping = MathF.Exp(-segment.Drag * deltaTime);
            segment.Velocity *= damping;
            segment.Spin *= damping;
            if (segment.Velocity.LengthSquared() < 4f && MathF.Abs(segment.Spin) < .05f)
            {
                segment.Settled = true;
                segment.Velocity = Vector2.Zero;
                segment.Spin = 0f;
                world.AddComponent(entity, new NavigationObstacleComponent(ObstacleBounds(segment)));
            }
        }
    }
}
