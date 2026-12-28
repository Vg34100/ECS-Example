using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Story.Components;

namespace ECS_Base.Mechanics.VectorArena.Story.Systems
{
    /// <summary>
    /// Blinking hazard lasers: advance each beam's OFF / WARNING / ON cycle and hurt the player on contact while ON.
    /// A touch deals the beam's damage once, grants short i-frames and pushes the player out of the beam.
    /// </summary>
    public class HazardGridSystem
    {
        /// <summary>I-frames after a laser touch, so a beam costs about one hit per second, not one per frame.</summary>
        public const float HitInvulnerability = .9f;
        /// <summary>Player half-size: the beam touches the player when its centre is this close (plus half the beam).</summary>
        public const float PlayerRadius = 12f;

        private readonly StatsSystem _statsSystem;
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Vector2> _onPlayerHit;

        public HazardGridSystem(StatsSystem statsSystem = null, Func<World, bool> isSuspended = null, Action<World, Entity, Vector2> onPlayerHit = null)
        {
            _statsSystem = statsSystem;
            _isSuspended = isSuspended;
            _onPlayerHit = onPlayerHit;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended != null && _isSuspended(world)) return;
            Vector2 playerCenter = Vector2.Zero;
            Entity playerEntity = null;
            foreach (var player in world.Query<PlayerComponent, PositionComponent>())
            {
                playerEntity = player;
                playerCenter = world.GetComponent<PositionComponent>(player).Value + new Vector2(14f, 14f);
                break;
            }

            foreach (var entity in world.Query<HazardLaserComponent>())
            {
                var laser = world.GetComponent<HazardLaserComponent>(entity);
                Advance(ref laser, deltaTime);

                if (laser.Rewritten)
                {
                    if (laser.IsActive) BurnEnemies(world, entity, laser, deltaTime);
                }
                else if (laser.IsActive && playerEntity != null && _statsSystem != null &&
                    DistancePointToSegment(playerCenter, laser.Start, laser.End, out Vector2 closest) <= PlayerRadius + laser.Thickness / 2f)
                {
                    if (_statsSystem.ApplyDamage(world, playerEntity, laser.Damage, entity) > 0f)
                    {
                        InvulnerabilitySystem.Grant(world, playerEntity, HitInvulnerability);
                        Vector2 away = playerCenter - closest;
                        if (away.LengthSquared() < .01f) away = new Vector2(-(laser.End - laser.Start).Y, (laser.End - laser.Start).X);
                        if (away.LengthSquared() > .01f) away.Normalize();
                        world.AddComponent(playerEntity, new KnockbackComponent(away * Data.ArenaPlayerKnockback.HazardLaser, 9f));
                        _onPlayerHit?.Invoke(world, playerEntity, away);
                    }
                }

                world.AddComponent(entity, laser);
            }
        }

        /// <summary>A rewritten beam: every hostile body it crosses loses <see cref="Data.ArenaRewriteTuning.RewrittenLaserDamagePerSecond"/> a second (boss segments too).</summary>
        private void BurnEnemies(World world, Entity source, HazardLaserComponent laser, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            float damage = ECS_Base.Mechanics.VectorArena.Data.ArenaRewriteTuning.RewrittenLaserDamagePerSecond * deltaTime;
            foreach (var enemy in world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaEnemyComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(enemy);
                if (stats.IsDead || stats.IsProtected) continue;
                if (world.TryGetComponent<ECS_Base.Mechanics.AI.Components.FactionComponent>(enemy, out var faction) && faction.Value != ECS_Base.Mechanics.AI.Components.Faction.Enemy) continue;
                Vector2 center = ECS_Base.Mechanics.Collision.EntityBounds.Center(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                float reach = ECS_Base.Mechanics.Collision.EntityBounds.Radius(world, enemy) * .5f + laser.Thickness * .5f;
                if (DistancePointToSegment(center, laser.Start, laser.End, out _) > reach) continue;
                if (_statsSystem != null) _statsSystem.ApplyDamage(world, enemy, damage, source);
                else { stats.TakeDamage(damage); world.AddComponent(enemy, stats); }
            }
        }

        /// <summary>Moves the beam's cycle (and sweep) forward by <paramref name="deltaTime"/>.</summary>
        public static void Advance(ref HazardLaserComponent laser, float deltaTime)
        {
            if (laser.CycleDuration > 0f)
            {
                laser.CycleTimer = (laser.CycleTimer + deltaTime) % laser.CycleDuration;
                var (on, warning) = HazardLaserComponent.Phase(laser.CycleTimer, laser.CycleDuration, laser.OnDuration, laser.WarningDuration);
                laser.IsActive = on;
                laser.IsWarning = warning;
            }
            else
            {
                laser.IsActive = true;
                laser.IsWarning = false;
            }

            if (laser.SweepSpeed != 0f)
            {
                // Swing about the start point by +-0.45 rad around the beam's original angle.
                float previousOffset = MathF.Sin(laser.SweepTimer * laser.SweepSpeed) * .45f;
                laser.SweepTimer += deltaTime;
                float offset = MathF.Sin(laser.SweepTimer * laser.SweepSpeed) * .45f;
                Vector2 arm = laser.End - laser.Start;
                float baseAngle = MathF.Atan2(arm.Y, arm.X) - previousOffset;
                float length = arm.Length();
                laser.End = laser.Start + new Vector2(MathF.Cos(baseAngle + offset), MathF.Sin(baseAngle + offset)) * length;
            }
        }

        private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b, out Vector2 projection)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 0.0001f) { projection = a; return Vector2.Distance(point, a); }
            float t = MathHelper.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
            projection = a + ab * t;
            return Vector2.Distance(point, projection);
        }
    }
}
