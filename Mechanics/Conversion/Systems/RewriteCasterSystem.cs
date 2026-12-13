using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Conversion.Systems
{
    /// <summary>
    /// Runs <see cref="RewriteCasterComponent"/>s: enemy-side rewriting. A resting caster waits out its cooldown; a free one
    /// locks the nearest converted unit of its target faction in range (never a player) and fills; a hit on the caster
    /// breaks it (a <see cref="ProjectileHitEventComponent"/> naming it this frame, or lower health than at lock-on), as do
    /// the target dying, drifting past the break range or no longer being converted. Completion calls the game, which
    /// decides what switching back means. Run it after the damage systems (the hit events live one frame).
    /// </summary>
    public class RewriteCasterSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Entity> _onComplete;
        private readonly Action<World, Entity, Entity> _onBroken;

        /// <param name="isSuspended">True while gameplay is paused: everything holds.</param>
        /// <param name="onComplete">(world, caster, target): the channel landed; the game switches the target back.</param>
        /// <param name="onBroken">(world, caster, target or null): the channel broke (presentation, radio).</param>
        public RewriteCasterSystem(Func<World, bool> isSuspended, Action<World, Entity, Entity> onComplete, Action<World, Entity, Entity> onBroken = null)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _onComplete = onComplete;
            _onBroken = onBroken;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || _isSuspended(world)) return;
            foreach (var caster in world.Query<RewriteCasterComponent, PositionComponent>().ToList())
            {
                if (!world.GetEntities().Contains(caster)) continue;
                var c = world.GetComponent<RewriteCasterComponent>(caster);
                Step(world, caster, ref c, deltaTime);
                if (world.GetEntities().Contains(caster)) world.AddComponent(caster, c);
            }
        }

        /// <summary>A unit this caster may take back: converted, counted, of its target faction, alive, never a player.</summary>
        public static bool IsTarget(World world, Entity target, Faction targetFaction)
        {
            if (target == null || !world.GetEntities().Contains(target)) return false;
            if (world.HasComponent<PlayerComponent>(target)) return false;
            if (!world.TryGetComponent<ConvertedComponent>(target, out var converted) || converted.Free) return false;
            if (!world.TryGetComponent<FactionComponent>(target, out var faction) || faction.Value != targetFaction) return false;
            if (world.TryGetComponent<StatsComponent>(target, out var stats) && (stats.IsDead || stats.Health <= 0f)) return false;
            return world.HasComponent<PositionComponent>(target);
        }

        private void Step(World world, Entity caster, ref RewriteCasterComponent c, float deltaTime)
        {
            c.SinceBreak += deltaTime;
            bool hasStats = world.TryGetComponent<StatsComponent>(caster, out var stats);
            if (hasStats && (stats.IsDead || stats.Health <= 0f))
            {
                if (c.IsChanneling) Break(world, caster, ref c);
                return;
            }
            if (!c.IsChanneling)
            {
                if (c.CooldownRemaining > 0f) { c.CooldownRemaining = Math.Max(0f, c.CooldownRemaining - deltaTime); return; }
                var found = Nearest(world, caster, c);
                if (found == null) return;
                c.TargetId = found.Id;
                c.Progress = 0f;
                c.HealthAtLock = hasStats ? stats.Health : 0f;
                return; // fills from the next frame (a hit this frame does not count against a channel that had not started)
            }

            var target = EntityLookup.Find(world, c.TargetId);
            bool hit = WasHit(world, caster) || (hasStats && stats.Health < c.HealthAtLock - 1e-4f);
            if (hit || !IsTarget(world, target, c.TargetFaction) || Vector2.Distance(Center(world, caster), Center(world, target)) > c.BreakRange)
            {
                Break(world, caster, ref c, target);
                return;
            }
            c.Progress += deltaTime;
            if (c.Progress + 1e-5f < c.Seconds) return;
            c.Completions++;
            c.TargetId = -1; c.Progress = 0f; c.CooldownRemaining = c.Cooldown;
            _onComplete?.Invoke(world, caster, target);
        }

        private void Break(World world, Entity caster, ref RewriteCasterComponent c, Entity target = null)
        {
            c.Breaks++;
            c.TargetId = -1; c.Progress = 0f; c.CooldownRemaining = c.Cooldown; c.SinceBreak = 0f;
            _onBroken?.Invoke(world, caster, target);
        }

        private static bool WasHit(World world, Entity caster)
        {
            foreach (var hit in world.Query<ProjectileHitEventComponent>())
                if (world.GetComponent<ProjectileHitEventComponent>(hit).TargetId == caster.Id) return true;
            return false;
        }

        private static Entity Nearest(World world, Entity caster, RewriteCasterComponent c)
        {
            Vector2 self = Center(world, caster);
            Entity best = null;
            float bestDistance = c.Range * c.Range;
            foreach (var candidate in world.Query<ConvertedComponent, PositionComponent>().ToList())
            {
                if (candidate.Id == caster.Id || !IsTarget(world, candidate, c.TargetFaction)) continue;
                float d = Vector2.DistanceSquared(self, Center(world, candidate));
                if (d <= bestDistance) { bestDistance = d; best = candidate; }
            }
            return best;
        }

        public static Vector2 Center(World world, Entity entity) =>
            EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
    }
}
