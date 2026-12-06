using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Graze.Systems
{
    /// <summary>
    /// Grazing: hostile shots that pass close to a <see cref="GrazerComponent"/> without touching it fill its meter.
    /// Each frame a shot's path (last position to this one) is measured against the grazer's centre; the shot is
    /// tracked from the moment it is inside the outer radius, and judged once it starts moving away (closest approach).
    /// A shot that hits is normally removed before that moment, so it never counts. A shot that overlaps the grazer
    /// (inside the inner radius) never counts either, unless the grazer is phasing (a dash through it): then it counts at
    /// once, worth <see cref="GrazerComponent.PhaseWorth"/>. The path is measured relative to the grazer's own motion
    /// (its velocity), so a fast dash past a shot is judged correctly. The prototype supplies which shots count, whether
    /// the grazer can graze right now (not during i-frames after a hit), whether it is phasing, and what a graze and a
    /// full meter do.
    /// </summary>
    public class GrazeSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, IEnumerable<Entity>> _candidates;
        private readonly Func<World, Entity, bool> _canGraze;
        private readonly Action<World, GrazeEvent> _onGraze;
        private readonly Action<World, Entity> _onFull;
        private readonly Func<World, Entity, bool> _isPhasing;

        /// <param name="isSuspended">True while gameplay is paused: nothing is tracked.</param>
        /// <param name="candidates">Shots that can be grazed (hostile projectiles; beams are not shots).</param>
        /// <param name="canGraze">Optional: false while the grazer cannot earn (e.g. invulnerable).</param>
        /// <param name="onGraze">Called for every judged graze (counted or rate-limited).</param>
        /// <param name="onFull">Called when a graze fills the meter (it is emptied first).</param>
        /// <param name="isPhasing">Optional: true while the grazer passes through shots on purpose (a dash): overlapping shots count.</param>
        public GrazeSystem(Func<World, bool> isSuspended, Func<World, IEnumerable<Entity>> candidates, Func<World, Entity, bool> canGraze,
            Action<World, GrazeEvent> onGraze, Action<World, Entity> onFull, Func<World, Entity, bool> isPhasing = null)
        {
            _isPhasing = isPhasing ?? ((_, _) => false);
            _isSuspended = isSuspended ?? (_ => false);
            _candidates = candidates ?? (_ => Enumerable.Empty<Entity>());
            _canGraze = canGraze ?? ((_, _) => true);
            _onGraze = onGraze;
            _onFull = onFull;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            var grazers = world.Query<GrazerComponent, PositionComponent>().ToList();
            if (grazers.Count == 0) return;
            foreach (var grazer in grazers)
            {
                var g = world.GetComponent<GrazerComponent>(grazer);
                g.SinceLastCounted += deltaTime;
                if (g.MeterLock > 0f) g.MeterLock = Math.Max(0f, g.MeterLock - deltaTime);
                world.AddComponent(grazer, g);
            }

            // Snapshot: callbacks remove shots (a full meter can clear them all).
            foreach (var shot in _candidates(world).ToList())
            {
                if (!world.TryGetComponent<PositionComponent>(shot, out var shotPosition)) continue;
                bool tracked = world.TryGetComponent<GrazeTrackComponent>(shot, out var track);
                if (tracked && track.Done) continue;
                Vector2 now = EntityBounds.Center(world, shot, shotPosition.Value);
                Vector2 previous = world.TryGetComponent<VelocityComponent>(shot, out var velocity) ? now - velocity.Value * deltaTime : now;

                Entity grazer = null;
                if (tracked) grazer = grazers.FirstOrDefault(e => e.Id == track.GrazerId);
                else
                {
                    float nearest = float.MaxValue;
                    foreach (var candidate in grazers)
                    {
                        var c = world.GetComponent<GrazerComponent>(candidate);
                        float d = RelativeClosest(world, candidate, previous, now, deltaTime, out _).Length();
                        if (d <= c.OuterRadius && d < nearest) { nearest = d; grazer = candidate; }
                    }
                }
                if (grazer == null || !world.HasComponent<GrazerComponent>(grazer))
                {
                    if (tracked) { track.Done = true; world.AddComponent(shot, track); }
                    continue;
                }

                Vector2 closestOffset = RelativeClosest(world, grazer, previous, now, deltaTime, out var center);
                float pathDistance = closestOffset.Length();
                Vector2 closest = center + closestOffset;
                float distanceNow = Vector2.Distance(now, center);
                if (!tracked) track = new GrazeTrackComponent { GrazerId = grazer.Id, MinDistance = pathDistance, LastDistance = distanceNow, ClosestPoint = closest };
                else if (pathDistance < track.MinDistance) { track.MinDistance = pathDistance; track.ClosestPoint = closest; }

                var settings = world.GetComponent<GrazerComponent>(grazer);
                // Past the closest approach (this frame's path or an earlier one came nearer than where it is now).
                bool movingAway = distanceNow > track.MinDistance + .5f;
                track.LastDistance = distanceNow;
                if (track.MinDistance < settings.InnerRadius)
                {
                    // Touched the hull: a hit (never a graze), unless the grazer is phasing through it on purpose.
                    track.Done = true;
                    if (settings.PhaseWorth > 0f && _isPhasing(world, grazer) && _canGraze(world, grazer))
                    {
                        world.AddComponent(shot, track);
                        Judge(world, grazer, shot, track, settings.PhaseWorth, true);
                        continue;
                    }
                }
                else if (movingAway)
                {
                    track.Done = true;
                    if (track.MinDistance <= settings.OuterRadius && _canGraze(world, grazer))
                    {
                        world.AddComponent(shot, track);
                        Judge(world, grazer, shot, track, 1f, false);
                        continue;
                    }
                }
                world.AddComponent(shot, track);
            }
        }

        /// <summary>
        /// The shot's closest approach this frame, as an offset from the grazer's centre, measured in the grazer's frame
        /// (its own motion this frame taken out), so a grazer dashing past a slow shot sweeps it properly.
        /// </summary>
        private static Vector2 RelativeClosest(World world, Entity grazer, Vector2 shotPrevious, Vector2 shotNow, float deltaTime, out Vector2 center)
        {
            center = CenterOf(world, grazer);
            Vector2 grazerStep = world.TryGetComponent<VelocityComponent>(grazer, out var velocity) ? velocity.Value * deltaTime : Vector2.Zero;
            return SegmentMath.ClosestPoint(shotPrevious - (center - grazerStep), shotNow - center, Vector2.Zero);
        }

        /// <summary>A shot passed in the band (or through, phasing): fills the meter (unless rate-limited or locked), reports, and fires a full meter.</summary>
        private void Judge(World world, Entity grazer, Entity shot, GrazeTrackComponent track, float worth, bool phased)
        {
            var g = world.GetComponent<GrazerComponent>(grazer);
            bool counted = g.SinceLastCounted >= g.MinInterval && g.MeterLock <= 0f;
            bool full = false;
            if (counted)
            {
                g.SinceLastCounted = 0f;
                g.TotalGrazes++;
                g.Meter += worth;
                if (g.MeterMax > 0f && g.Meter >= g.MeterMax - 1e-4f) { full = true; }
            }
            float fill = full ? 1f : g.Fill;
            if (full) g.Meter = 0f;
            world.AddComponent(grazer, g);
            _onGraze?.Invoke(world, new GrazeEvent { Grazer = grazer, Shot = shot, Point = track.ClosestPoint, Distance = track.MinDistance, Counted = counted, Fill = fill, Phased = phased, Worth = counted ? worth : 0f });
            if (full) _onFull?.Invoke(world, grazer);
        }

        private static Vector2 CenterOf(World world, Entity entity) => EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);

        /// <summary>Takes <paramref name="fraction"/> of the meter away (e.g. half on a hit).</summary>
        public static void Drain(World world, Entity grazer, float fraction)
        {
            if (!world.TryGetComponent<GrazerComponent>(grazer, out var g)) return;
            g.Meter = MathF.Floor(g.Meter * (1f - Math.Clamp(fraction, 0f, 1f)));
            world.AddComponent(grazer, g);
        }
    }
}
