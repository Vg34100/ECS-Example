using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Codex.Components;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Codex.Systems
{
    /// <summary>
    /// Feeds a <see cref="CodexLog"/> from the world: subjects near an observer (or flagged DiscoverOnSpawn) are
    /// discovered and counted as an encounter; dead subjects count a kill (not when they blew themselves up,
    /// <see cref="SelfDestructedComponent"/>) and, if they track time, the fastest kill. Run it after damage is applied
    /// and before the game removes dead entities.
    /// </summary>
    public class CodexTrackingSystem
    {
        private readonly Func<CodexLog> _log;
        private readonly Func<World, bool> _isSuspended;

        /// <param name="log">The live log (read each frame, so a swapped or reloaded log is picked up).</param>
        /// <param name="isSuspended">True while the game is paused or in a menu: ages stop.</param>
        public CodexTrackingSystem(Func<CodexLog> log, Func<World, bool> isSuspended = null)
        {
            _log = log;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var log = _log?.Invoke();
            if (log == null) return;
            bool suspended = _isSuspended?.Invoke(world) ?? false;

            var observers = new List<(Vector2 Center, float Radius)>();
            foreach (var entity in world.Query<CodexObserverComponent, PositionComponent>())
                observers.Add((Center(world, entity), world.GetComponent<CodexObserverComponent>(entity).Radius));

            foreach (var entity in world.Query<CodexSubjectComponent>().ToList())
            {
                var subject = world.GetComponent<CodexSubjectComponent>(entity);
                if (subject.Resolved || string.IsNullOrEmpty(subject.EntryId)) continue;
                bool changed = false;

                if (!subject.Seen && (subject.DiscoverOnSpawn || IsObserved(world, entity, observers)))
                {
                    subject.Seen = true;
                    log.Discover(subject.EntryId);
                    log.Add(subject.EntryId, CodexStats.Encounters);
                    changed = true;
                }
                if (!suspended && deltaTime > 0f) { subject.Age += deltaTime; changed = true; }

                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && (stats.IsDead || stats.Health <= 0f))
                {
                    subject.Resolved = true;
                    changed = true;
                    if (!world.HasComponent<SelfDestructedComponent>(entity))
                        RecordKill(log, subject);
                }
                if (changed) world.AddComponent(entity, subject);
            }
        }

        /// <summary>Counts a kill for <paramref name="subject"/> (also discovers it: killing something reveals it).</summary>
        public static void RecordKill(CodexLog log, CodexSubjectComponent subject)
        {
            log.Discover(subject.EntryId);
            if (subject.CountsKill)
            {
                log.Add(subject.EntryId, CodexStats.Kills);
                if (!string.IsNullOrEmpty(subject.Variant)) log.Add(subject.EntryId, CodexStats.Variant(CodexStats.Kills, subject.Variant));
                if (subject.TracksTime && subject.Age > 0f)
                {
                    log.RecordLowest(subject.EntryId, CodexStats.BestTime, subject.Age);
                    if (!string.IsNullOrEmpty(subject.Variant)) log.RecordLowest(subject.EntryId, CodexStats.Variant(CodexStats.BestTime, subject.Variant), subject.Age);
                }
            }
        }

        private static bool IsObserved(World world, Entity entity, List<(Vector2 Center, float Radius)> observers)
        {
            if (observers.Count == 0 || !world.HasComponent<PositionComponent>(entity)) return false;
            Vector2 center = Center(world, entity);
            foreach (var observer in observers)
                if (Vector2.DistanceSquared(center, observer.Center) <= observer.Radius * observer.Radius) return true;
            return false;
        }

        private static Vector2 Center(World world, Entity entity)
        {
            Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                position += new Vector2(collider.Bounds.X + collider.Bounds.Width / 2f, collider.Bounds.Y + collider.Bounds.Height / 2f);
            return position;
        }
    }
}
