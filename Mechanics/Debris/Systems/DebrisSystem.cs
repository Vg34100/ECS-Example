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
    /// Debris shapes: ages them (removed at the end of their lifetime), stops the shots the prototype lists when a shot's
    /// path this frame crosses one of their edges (swept, so fast shots cannot skip a thin edge), breaks them after their
    /// hits, and publishes each as a <see cref="NavigationObstacleComponent"/> box. <see cref="Spawn"/> keeps at most a cap
    /// of shapes (oldest go first); <see cref="Overlaps"/> lets the prototype skip a shape dropped on top of another.
    /// What blocks and what a block or a break looks like are the prototype's callbacks.
    /// </summary>
    public class DebrisSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, IEnumerable<Entity>> _blockable;
        private readonly Action<World, Entity, Entity, Vector2> _onBlocked;
        private readonly Action<World, Entity> _onBroken;

        /// <param name="isSuspended">True while gameplay is paused.</param>
        /// <param name="blockable">Shots that debris stops (e.g. hostile projectiles only).</param>
        /// <param name="onBlocked">(world, shot, shape, point): the shot hit the shape's edge. The callback removes the shot.</param>
        /// <param name="onBroken">(world, shape): a breakable shape used its last hit (called before it is removed).</param>
        public DebrisSystem(Func<World, bool> isSuspended, Func<World, IEnumerable<Entity>> blockable,
            Action<World, Entity, Entity, Vector2> onBlocked, Action<World, Entity> onBroken = null)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _blockable = blockable ?? (_ => Enumerable.Empty<Entity>());
            _onBlocked = onBlocked;
            _onBroken = onBroken;
        }

        /// <summary>Adds a shape (and its navigation box), then removes the oldest beyond <paramref name="cap"/> (0 = no cap).</summary>
        public static Entity Spawn(World world, DebrisShapeComponent shape, int cap)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, shape);
            world.AddComponent(entity, new NavigationObstacleComponent(ObstacleBounds(shape)));
            EnforceCap(world, cap);
            return entity;
        }

        /// <summary>
        /// True when <paramref name="candidate"/> would sit on top of a shape already there: its centre is inside one (or,
        /// for open shapes, within half its radius), or an existing one's centre is inside it.
        /// </summary>
        public static bool Overlaps(World world, DebrisShapeComponent candidate)
        {
            foreach (var entity in world.Query<DebrisShapeComponent>())
            {
                var other = world.GetComponent<DebrisShapeComponent>(entity);
                if (Covers(other, candidate.Center) || Covers(candidate, other.Center)) return true;
            }
            return false;
        }

        private static bool Covers(DebrisShapeComponent shape, Vector2 point) =>
            shape.Closed ? shape.Contains(point) : Vector2.Distance(shape.Center, point) < shape.Radius * .5f;

        /// <summary>Removes the oldest shapes (lowest entity id) until at most <paramref name="cap"/> remain.</summary>
        public static int EnforceCap(World world, int cap)
        {
            if (cap <= 0) return 0;
            var all = world.Query<DebrisShapeComponent>().ToList();
            int extra = all.Count - cap;
            if (extra <= 0) return 0;
            foreach (var old in all.OrderBy(e => e.Id).Take(extra).ToList()) world.RemoveEntity(old);
            return extra;
        }

        public static int Count(World world) => world.Query<DebrisShapeComponent>().Count();

        public static void Clear(World world)
        {
            foreach (var entity in world.Query<DebrisShapeComponent>().ToList()) world.RemoveEntity(entity);
        }

        /// <summary>The box navigation routes around: the shape's bounds grown by its thickness (at least 3 px each side).</summary>
        public static Rectangle ObstacleBounds(DebrisShapeComponent shape)
        {
            if (shape.Points == null || shape.Points.Length == 0) return Rectangle.Empty;
            float pad = Math.Max(3f, shape.HalfThickness);
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (var p in shape.Points)
            {
                left = MathF.Min(left, p.X); right = MathF.Max(right, p.X);
                top = MathF.Min(top, p.Y); bottom = MathF.Max(bottom, p.Y);
            }
            int x = (int)MathF.Floor(left - pad), y = (int)MathF.Floor(top - pad);
            return new Rectangle(x, y, (int)MathF.Ceiling(right + pad) - x, (int)MathF.Ceiling(bottom + pad) - y);
        }

        /// <summary>
        /// Where a shot moving <paramref name="from"/> -> <paramref name="to"/> (radius <paramref name="radius"/>) first
        /// meets the shape's edges, if it does. A shot starting inside a closed shape is never stopped (it is leaving).
        /// </summary>
        public static bool TryHit(DebrisShapeComponent shape, Vector2 from, Vector2 to, float radius, out Vector2 point, out float along)
        {
            point = Vector2.Zero;
            along = float.MaxValue;
            float reach = radius + shape.HalfThickness;
            if (SegmentMath.PointDistance(from, to, shape.Center) > shape.Radius + reach) return false;
            if (shape.Contains(from)) return false;
            // Closed shapes only stop shots moving in through an edge (one just leaving is never caught on the way out).
            float winding = shape.Closed ? MathF.Sign(SignedArea(shape.Points)) : 0f;
            Vector2 step = to - from;
            bool hit = false;
            for (int i = 0; i < shape.EdgeCount; i++)
            {
                var (a, b) = shape.Edge(i);
                if (winding != 0f)
                {
                    Vector2 edge = b - a;
                    Vector2 outward = new Vector2(edge.Y, -edge.X) * winding;
                    if (Vector2.Dot(step, outward) >= 0f) continue;
                }
                float distance = SegmentMath.SegmentDistance(from, to, a, b, out var onEdge);
                if (distance > reach) continue;
                // First along the shot's path: the edge point nearest where the shot came from.
                float d = Vector2.DistanceSquared(from, onEdge);
                if (d < along) { along = d; point = onEdge; hit = true; }
            }
            return hit;
        }

        /// <summary>Shoelace area: positive when the corners run clockwise on screen (y down).</summary>
        private static float SignedArea(Vector2[] points)
        {
            float area = 0f;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++) area += points[j].X * points[i].Y - points[i].X * points[j].Y;
            return area * .5f;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            var shapes = world.Query<DebrisShapeComponent>().ToList();
            if (shapes.Count == 0) return;
            var live = new List<Entity>(shapes.Count);
            foreach (var entity in shapes)
            {
                var shape = world.GetComponent<DebrisShapeComponent>(entity);
                shape.Age += deltaTime;
                if (shape.Age >= shape.Lifetime) { world.RemoveEntity(entity); continue; }
                world.AddComponent(entity, shape);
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
                    if (!world.TryGetComponent<DebrisShapeComponent>(entity, out var shape)) continue;
                    if (TryHit(shape, previous, now, radius, out var point, out float along) && along < best) { best = along; hit = entity; hitPoint = point; }
                }
                if (hit == null) continue;
                _onBlocked?.Invoke(world, shot, hit, hitPoint);
                var struck = world.GetComponent<DebrisShapeComponent>(hit);
                if (struck.Unbreakable) continue;
                struck.HitsLeft--;
                world.AddComponent(hit, struck);
                if (struck.HitsLeft > 0) continue;
                _onBroken?.Invoke(world, hit);
                live.Remove(hit);
                world.RemoveEntity(hit);
            }
        }
    }
}
