using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Runs <see cref="SurfaceCycleComponent"/>s: picks a surfacing spot near the target (through
    /// <see cref="IsSpotFree"/>, a prototype check such as "floor tile"), tunnels there while hidden, then rises, stays
    /// exposed and sinks. Writes velocity (zero above ground) and the invulnerable override (hidden = can't be hit).
    /// Run it after TargetMovementSystem so its velocity wins.
    /// </summary>
    public class SurfaceCycleSystem
    {
        private readonly Func<World, bool> _isSuspended;
        /// <summary>Prototype rule for where a body may surface (center point). Null = anywhere.</summary>
        public Func<World, Vector2, bool> IsSpotFree { get; set; }

        public SurfaceCycleSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            var random = WorldRandom.Get(world);
            foreach (var entity in world.Query<SurfaceCycleComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var cycle = world.GetComponent<SurfaceCycleComponent>(entity);
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                Vector2 self = EntityBounds.Center(world, entity, position);
                Vector2 velocity = Vector2.Zero;
                cycle.Timer -= deltaTime;
                switch (cycle.Phase)
                {
                    case SurfacePhase.Hidden:
                        if (cycle.SurfaceSpot == Vector2.Zero) cycle.SurfaceSpot = PickSpot(world, entity, self, cycle, random);
                        Vector2 toSpot = cycle.SurfaceSpot - self;
                        float distance = toSpot.Length();
                        if (distance > 2f) velocity = toSpot / distance * MathF.Min(cycle.TunnelSpeed, distance / MathF.Max(deltaTime, 1e-4f));
                        if (cycle.Timer <= 0f && distance <= 4f) Enter(ref cycle, SurfacePhase.Rising, cycle.RiseSeconds);
                        else if (cycle.Timer <= -2f) { cycle.SurfaceSpot = Vector2.Zero; cycle.Timer = 0f; } // stuck: pick again
                        break;
                    case SurfacePhase.Rising:
                        if (cycle.Timer <= 0f) Enter(ref cycle, SurfacePhase.Exposed, cycle.ExposedSeconds);
                        break;
                    case SurfacePhase.Exposed:
                        if (cycle.Timer <= 0f) Enter(ref cycle, SurfacePhase.Sinking, cycle.SinkSeconds);
                        break;
                    case SurfacePhase.Sinking:
                        if (cycle.Timer <= 0f) { Enter(ref cycle, SurfacePhase.Hidden, cycle.HiddenSeconds); cycle.SurfaceSpot = Vector2.Zero; }
                        break;
                }
                world.AddComponent(entity, cycle);
                if (world.TryGetComponent<VelocityComponent>(entity, out var v)) { v.Value = velocity; world.AddComponent(entity, v); }
                if (world.TryGetComponent<StatsComponent>(entity, out var s))
                {
                    bool hidden = !cycle.CanBeHit;
                    if (s.InvulnerableOverride != hidden) { s.InvulnerableOverride = hidden; world.AddComponent(entity, s); }
                }
            }
        }

        private static void Enter(ref SurfaceCycleComponent cycle, SurfacePhase phase, float seconds)
        {
            cycle.Phase = phase;
            cycle.Timer = seconds;
        }

        private Vector2 PickSpot(World world, Entity entity, Vector2 self, SurfaceCycleComponent cycle, Random random)
        {
            if (!TargetPoint.TryResolve(world, entity, out var target)) return self;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (float)(random.NextDouble() * MathHelper.TwoPi);
                var spot = target + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * cycle.SurfaceDistance;
                if (IsSpotFree == null || IsSpotFree(world, spot)) return spot;
            }
            return self;
        }
    }
}
