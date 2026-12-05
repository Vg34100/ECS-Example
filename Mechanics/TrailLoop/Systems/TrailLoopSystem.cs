using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TrailLoop.Components;
using ECS_Base.Mechanics.TrailLoop.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TrailLoop.Systems
{
    /// <summary>
    /// Trail loops ("close the shape"): every entity with a <see cref="TrailLoopComponent"/> lays a polyline behind it;
    /// when the newest segment crosses an older one (or comes back within the close radius), the enclosed polygon is
    /// reported with every candidate whose centre lies inside it. The game decides what candidates are (enemies, shots)
    /// and what a closed loop does (callback). The trail clears after a loop closes and waits out the cooldown.
    /// </summary>
    public class TrailLoopSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Entity, Vector2> _centerOf;
        private readonly Func<World, IEnumerable<Entity>> _candidates;
        private readonly Action<World, TrailLoopClosed> _onClosed;
        private readonly Func<World, Entity, bool> _shouldBreak;

        /// <param name="isSuspended">True while gameplay is paused (menus): trails neither age nor grow.</param>
        /// <param name="centerOf">Centre of an entity (trail head and candidate test point).</param>
        /// <param name="candidates">Entities a loop can enclose.</param>
        /// <param name="onClosed">Called once per closed loop.</param>
        /// <param name="shouldBreak">Optional: true wipes the trail this frame (e.g. the owner just took damage).</param>
        public TrailLoopSystem(Func<World, bool> isSuspended, Func<World, Entity, Vector2> centerOf, Func<World, IEnumerable<Entity>> candidates,
            Action<World, TrailLoopClosed> onClosed, Func<World, Entity, bool> shouldBreak = null)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _centerOf = centerOf;
            _candidates = candidates ?? (_ => Enumerable.Empty<Entity>());
            _onClosed = onClosed;
            _shouldBreak = shouldBreak;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            foreach (var entity in world.Query<TrailLoopComponent, PositionComponent>().ToList())
            {
                var trail = world.GetComponent<TrailLoopComponent>(entity);
                if (trail.Points == null) trail = TrailLoopComponent.Create(trail.Settings);
                if (_shouldBreak != null && _shouldBreak(world, entity))
                {
                    trail.Clear();
                    world.AddComponent(entity, trail);
                    continue;
                }
                Vector2 head = _centerOf != null ? _centerOf(world, entity) : world.GetComponent<PositionComponent>(entity).Value;
                var polygon = Step(ref trail, head, deltaTime);
                world.AddComponent(entity, trail);
                if (polygon == null) continue;
                var closed = new TrailLoopClosed { Owner = entity, Polygon = polygon, Area = TrailLoopGeometry.Area(polygon) };
                // Snapshot: the callback removes and damages entities.
                foreach (var candidate in _candidates(world).ToList())
                {
                    if (candidate == entity || !world.HasComponent<PositionComponent>(candidate)) continue;
                    Vector2 point = _centerOf != null ? _centerOf(world, candidate) : world.GetComponent<PositionComponent>(candidate).Value;
                    if (TrailLoopGeometry.Contains(polygon, point)) closed.Contained.Add(candidate);
                }
                _onClosed?.Invoke(world, closed);
            }
        }

        /// <summary>
        /// One step of a trail whose head is now at <paramref name="head"/>: ages and trims the tail, lays a point when the
        /// head has moved far enough, and returns the closed polygon when that new segment closes a loop of at least the
        /// minimum area (the trail is then cleared and the cooldown starts). Null otherwise. Pure: tests drive it directly.
        /// </summary>
        public static Vector2[] Step(ref TrailLoopComponent trail, Vector2 head, float deltaTime)
        {
            var settings = trail.Settings;
            for (int i = 0; i < trail.Ages.Count; i++) trail.Ages[i] += deltaTime;
            while (trail.Ages.Count > 0 && settings.MaxAge > 0f && trail.Ages[0] > settings.MaxAge)
            {
                trail.Ages.RemoveAt(0);
                trail.Points.RemoveAt(0);
            }
            if (trail.CooldownRemaining > 0f)
            {
                trail.CooldownRemaining = Math.Max(0f, trail.CooldownRemaining - deltaTime);
                trail.Clear();
                return null;
            }
            if (trail.Points.Count == 0)
            {
                trail.Points.Add(head);
                trail.Ages.Add(0f);
                return null;
            }
            if (Vector2.DistanceSquared(head, trail.Points[trail.Points.Count - 1]) < settings.SampleSpacing * settings.SampleSpacing) return null;

            var loop = FindLoop(trail.Points, head, settings);
            trail.Points.Add(head);
            trail.Ages.Add(0f);
            TrimLength(ref trail);
            if (loop == null || TrailLoopGeometry.Area(loop) < settings.MinArea) return null;
            trail.LoopsClosed++;
            trail.Clear();
            trail.CooldownRemaining = settings.Cooldown;
            return loop;
        }

        /// <summary>
        /// The loop the segment (last point -> <paramref name="head"/>) closes, or null. An exact crossing wins (the most
        /// recent one: the loop just drawn); otherwise the nearest old point within the close radius.
        /// </summary>
        internal static Vector2[] FindLoop(List<Vector2> points, Vector2 head, TrailLoopSettings settings)
        {
            int last = points.Count - 1;
            Vector2 from = points[last];
            // Segments i -> i+1; the one ending at the last point touches the new segment, so it is skipped.
            for (int i = last - 2; i >= 0; i--)
            {
                if (!TrailLoopGeometry.SegmentIntersection(points[i], points[i + 1], from, head, out var crossing)) continue;
                var polygon = new List<Vector2>(last - i + 1) { crossing };
                for (int k = i + 1; k <= last; k++) polygon.Add(points[k]);
                return polygon.Count >= 3 ? polygon.ToArray() : null;
            }
            if (settings.CloseRadius <= 0f) return null;
            int newest = last - Math.Max(2, settings.MinLoopPoints - 1);
            int best = -1;
            float bestDistance = settings.CloseRadius * settings.CloseRadius;
            for (int j = 0; j <= newest; j++)
            {
                float d = Vector2.DistanceSquared(points[j], head);
                if (d <= bestDistance) { bestDistance = d; best = j; }
            }
            if (best < 0) return null;
            var snapped = new List<Vector2>(last - best + 2);
            for (int k = best; k <= last; k++) snapped.Add(points[k]);
            snapped.Add(head);
            return snapped.Count >= 3 ? snapped.ToArray() : null;
        }

        private static void TrimLength(ref TrailLoopComponent trail)
        {
            float max = trail.Settings.MaxLength;
            if (max <= 0f) return;
            float length = trail.Length;
            while (trail.Points.Count > 2 && length > max)
            {
                length -= Vector2.Distance(trail.Points[0], trail.Points[1]);
                trail.Points.RemoveAt(0);
                trail.Ages.RemoveAt(0);
            }
        }
    }
}
