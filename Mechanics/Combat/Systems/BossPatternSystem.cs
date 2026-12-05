using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Runs data-driven boss recipes (<see cref="BossPatternRecipe"/>): owns the body's velocity while a
    /// <see cref="BossPatternRunnerComponent"/> is present, fires projectile requests, and emits
    /// content-neutral <see cref="BossActionRequestComponent"/>s the prototype turns into telegraphs and spawns.
    /// </summary>
    public class BossPatternSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public BossPatternSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            // Steps create request entities: snapshot first.
            foreach (var entity in world.Query<BossPatternRunnerComponent, PositionComponent, VelocityComponent>().ToList())
            {
                var runner = world.GetComponent<BossPatternRunnerComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (runner.Recipe == null || runner.Recipe.Phases.Length == 0) continue;
                Step(world, entity, ref runner, ref velocity, deltaTime);
                world.AddComponent(entity, runner);
                world.AddComponent(entity, velocity);
            }
        }

        /// <summary>
        /// Debug / sandbox: moves a live boss on to its next phase right away. A phase that ends at a health gate
        /// (<see cref="BossPatternPhase.ExitBelowHealth"/>) is left the honest way: health drops to just under the gate,
        /// so the bar and anything keyed to health agree. The switch itself goes through
        /// <see cref="BossPatternRunnerComponent.RequestedPhase"/> (the running step is abandoned). False if the entity has
        /// no runner, is dead, or its recipe is a single phase with no gate (nothing to skip to).
        /// </summary>
        public static bool SkipToNextPhase(World world, Entity entity)
        {
            if (!world.TryGetComponent<BossPatternRunnerComponent>(entity, out var runner) || runner.Recipe == null) return false;
            bool hasStats = world.TryGetComponent<StatsComponent>(entity, out var stats);
            if (hasStats && stats.IsDead) return false;
            int count = runner.Recipe.Phases.Length;
            var phase = runner.CurrentPhase;
            if (count == 0 || phase == null) return false;
            bool gated = phase.ExitBelowHealth > 0f && hasStats && stats.MaxHealth > 0f;
            if (count == 1 && !gated) return false;
            if (gated && stats.Health / stats.MaxHealth >= phase.ExitBelowHealth)
            {
                stats.Health = Math.Max(.01f, phase.ExitBelowHealth * stats.MaxHealth - .01f);
                world.AddComponent(entity, stats);
            }
            int next = runner.PhaseIndex + 1;
            if (next >= count) next = Math.Clamp(runner.Recipe.LoopFrom, 0, count - 1);
            runner.RequestedPhase = next;
            runner.InterruptStep = true;
            runner.Delay = 0f;
            world.AddComponent(entity, runner);
            return true;
        }

        /// <summary>Advances one entity's runner by <paramref name="deltaTime"/>. Exposed for tests.</summary>
        internal static void Step(World world, Entity entity, ref BossPatternRunnerComponent runner, ref VelocityComponent velocity, float deltaTime)
        {
            if (runner.Delay > 0f)
            {
                runner.Delay -= deltaTime;
                velocity.Value = Vector2.Zero;
                return;
            }
            if (runner.InterruptStep)
            {
                runner.InterruptStep = false;
                if (runner.RequestedPhase >= 0)
                {
                    if (runner.StepStarted && runner.CurrentStep?.Kind == BossStepKind.Windup && world.TryGetComponent<AttackWindupComponent>(entity, out var cancelled))
                    { cancelled.Remaining = 0f; world.AddComponent(entity, cancelled); }
                    AdvancePhase(ref runner, world, entity);
                }
            }
            // A health gate that must not wait for the step to finish.
            var gated = runner.CurrentPhase;
            if (gated != null && gated.InterruptBelowHealth && gated.ExitBelowHealth > 0f && HealthFraction(world, entity) < gated.ExitBelowHealth)
            {
                if (runner.StepStarted && runner.CurrentStep?.Kind == BossStepKind.Windup && world.TryGetComponent<AttackWindupComponent>(entity, out var abandoned))
                { abandoned.Remaining = 0f; world.AddComponent(entity, abandoned); }
                AdvancePhase(ref runner, world, entity);
            }
            // Guard against empty phases: skip forward at most once per phase.
            for (int guard = 0; guard <= runner.Recipe.Phases.Length && runner.CurrentStep == null; guard++)
                AdvancePhase(ref runner, world, entity);
            var step = runner.CurrentStep;
            if (step == null) return;

            Vector2 self = Center(world, entity);
            bool hasTarget = TargetPoint.TryResolve(world, entity, out Vector2 target);
            if (!runner.StepStarted) BeginStep(world, entity, ref runner, step, self, hasTarget ? target : self + runner.AimDirection * 100f);

            float remaining = runner.StepTimer;
            runner.StepTimer -= deltaTime;
            bool endEarly = false;
            switch (step.Kind)
            {
                case BossStepKind.Hold:
                    velocity.Value = Vector2.Zero;
                    break;
                case BossStepKind.Windup:
                    velocity.Value = Vector2.Zero;
                    if (world.TryGetComponent<AttackWindupComponent>(entity, out var windup))
                    {
                        windup.Remaining = Math.Max(0f, runner.StepTimer);
                        windup.AimDirection = runner.AimDirection;
                        world.AddComponent(entity, windup);
                    }
                    break;
                case BossStepKind.Hop:
                    // Cover what is left of the way in the time left, so the body lands exactly on the telegraphed spot.
                    velocity.Value = (runner.AimPoint - self) / Math.Max(remaining, Math.Max(deltaTime, .0001f));
                    break;
                case BossStepKind.Dash:
                    velocity.Value = runner.AimDirection * step.Speed;
                    if (step.StopAtBounds && !InsideBounds(world, entity, runner.Bounds, self + velocity.Value * deltaTime)) endEarly = true;
                    break;
                case BossStepKind.Reposition:
                {
                    Vector2 offset = runner.AimPoint - self;
                    float distance = offset.Length();
                    float travel = step.Speed * deltaTime;
                    if (distance <= Math.Max(2f, travel)) { velocity.Value = deltaTime > 0f ? offset / deltaTime : Vector2.Zero; endEarly = true; }
                    else velocity.Value = offset / distance * step.Speed;
                    break;
                }
                case BossStepKind.Hover:
                {
                    if (!hasTarget) { velocity.Value = Vector2.Zero; break; }
                    Vector2 away = self - target;
                    float distance = away.Length();
                    Vector2 radial = distance > .01f ? away / distance : Vector2.UnitY;
                    Vector2 tangent = new Vector2(-radial.Y, radial.X);
                    float rangeError = MathHelper.Clamp((step.Distance - distance) / 60f, -1f, 1f);
                    Vector2 desired = radial * rangeError + tangent * .6f;
                    velocity.Value = desired.LengthSquared() > .0001f ? Vector2.Normalize(desired) * step.Speed : Vector2.Zero;
                    // Drifting out of the arena: head back toward its middle instead.
                    if (!InsideBounds(world, entity, runner.Bounds, self + velocity.Value * .25f))
                    {
                        Vector2 inward = runner.Bounds.Center.ToVector2() - self;
                        velocity.Value = inward.LengthSquared() > .01f ? Vector2.Normalize(inward) * step.Speed : Vector2.Zero;
                    }
                    break;
                }
                case BossStepKind.Coast:
                    break;
            }

            if (step.ShotCount > 0 && step.FireInterval > 0f)
            {
                runner.FireTimer -= deltaTime;
                if (runner.FireTimer <= 0f)
                {
                    runner.FireTimer += step.FireInterval;
                    FireVolley(world, step, self, hasTarget ? target : self + runner.AimDirection, runner.AimDirection);
                }
            }

            if (runner.StepTimer <= 0f || endEarly)
            {
                if (step.Kind == BossStepKind.Windup && world.TryGetComponent<AttackWindupComponent>(entity, out var finished))
                { finished.Remaining = 0f; world.AddComponent(entity, finished); }
                if (!string.IsNullOrEmpty(step.EndActionId))
                    Emit(world, entity, step.EndActionId, Center(world, entity) + velocity.Value * deltaTime, runner.AimDirection, step.Magnitude);
                // Hop/Reposition keep this frame's velocity so the final bit of travel lands; the next step sets its own.
                if (step.Kind == BossStepKind.Dash) velocity.Value = Vector2.Zero;
                NextStep(ref runner, world, entity);
            }
        }

        private static void BeginStep(World world, Entity entity, ref BossPatternRunnerComponent runner, BossPatternStep step, Vector2 self, Vector2 target)
        {
            var phase = runner.CurrentPhase;
            if (runner.StepIndex == 0 && runner.Loop == 0 && phase != null && !string.IsNullOrEmpty(phase.EnterActionId))
                Emit(world, entity, phase.EnterActionId, self, runner.AimDirection, phase.EnterMagnitude);
            runner.StepStarted = true;
            runner.StepTimer = step.Duration + (step.DurationJitter > 0f ? WorldRandom.NextFloat(world) * step.DurationJitter : 0f);
            runner.StepOrigin = self;
            runner.FireTimer = 0f;
            Vector2 half = HalfSize(world, entity);
            Rectangle inner = Inset(runner.Bounds, half);
            switch (step.Aim)
            {
                case BossAimMode.Target:
                {
                    Vector2 offset = target - self;
                    if (step.Distance > 0f && offset.LengthSquared() > step.Distance * step.Distance) offset = Vector2.Normalize(offset) * step.Distance;
                    runner.AimPoint = Clamp(self + offset, inner);
                    Vector2 direction = target - self;
                    runner.AimDirection = direction.LengthSquared() > .0001f ? Vector2.Normalize(direction) : runner.AimDirection;
                    break;
                }
                case BossAimMode.LaneAcross:
                {
                    bool fromLeft = self.X < runner.Bounds.Center.X;
                    float y = MathHelper.Clamp(target.Y, inner.Top, inner.Bottom);
                    runner.AimPoint = new Vector2(fromLeft ? inner.Left : inner.Right, y);
                    runner.AimDirection = fromLeft ? Vector2.UnitX : -Vector2.UnitX;
                    break;
                }
            }
            if (step.Kind == BossStepKind.Windup && world.TryGetComponent<AttackWindupComponent>(entity, out var windup))
            {
                windup.Duration = runner.StepTimer;
                windup.Remaining = runner.StepTimer;
                windup.AimDirection = runner.AimDirection;
                world.AddComponent(entity, windup);
            }
            if (!string.IsNullOrEmpty(step.ActionId))
                Emit(world, entity, step.ActionId, runner.AimPoint == Vector2.Zero ? self : runner.AimPoint, runner.AimDirection, step.Magnitude > 0f ? step.Magnitude : runner.StepTimer);
            if (step.ShotCount > 0 && step.FireInterval <= 0f)
                FireVolley(world, step, self, target, runner.AimDirection);
        }

        private static void NextStep(ref BossPatternRunnerComponent runner, World world, Entity entity)
        {
            runner.StepStarted = false;
            var phase = runner.CurrentPhase;
            runner.StepIndex++;
            bool forced = runner.RequestedPhase >= 0;
            bool lowHealth = phase != null && phase.ExitBelowHealth > 0f && HealthFraction(world, entity) < phase.ExitBelowHealth;
            if (forced || lowHealth) { AdvancePhase(ref runner, world, entity); return; }
            if (phase != null && runner.StepIndex >= phase.Steps.Length)
            {
                runner.StepIndex = 0;
                runner.Loop++;
                if (runner.Loop >= Math.Max(1, phase.Loops)) AdvancePhase(ref runner, world, entity);
            }
        }

        private static void AdvancePhase(ref BossPatternRunnerComponent runner, World world, Entity entity)
        {
            int count = runner.Recipe.Phases.Length;
            int next = runner.RequestedPhase >= 0 ? runner.RequestedPhase : runner.PhaseIndex + 1;
            if (next >= count) next = Math.Clamp(runner.Recipe.LoopFrom, 0, count - 1);
            // Skip phases the boss has already dropped below.
            for (int guard = 0; guard < count && runner.RequestedPhase < 0; guard++)
            {
                var candidate = runner.Recipe.Phases[next];
                if (candidate.ExitBelowHealth <= 0f || HealthFraction(world, entity) >= candidate.ExitBelowHealth) break;
                next = next + 1 >= count ? Math.Clamp(runner.Recipe.LoopFrom, 0, count - 1) : next + 1;
            }
            runner.RequestedPhase = -1;
            runner.PhaseIndex = next;
            runner.StepIndex = 0;
            runner.Loop = 0;
            runner.StepStarted = false;
            runner.PhasesEntered++;
        }

        private static void FireVolley(World world, BossPatternStep step, Vector2 source, Vector2 target, Vector2 lockedDirection)
        {
            Vector2 direction = step.TrackTarget ? target - source : lockedDirection;
            if (direction.LengthSquared() < .0001f) direction = lockedDirection;
            if (direction.LengthSquared() < .0001f) return;
            direction.Normalize();
            float baseAngle = MathF.Atan2(direction.Y, direction.X);
            for (int i = 0; i < step.ShotCount; i++)
            {
                float t = step.ShotCount == 1 ? 0f : i / (float)(step.ShotCount - 1) - .5f;
                float angle = baseAngle + t * step.ShotSpread;
                var request = world.CreateEntity();
                world.AddComponent(request, new PositionComponent(source.X, source.Y));
                world.AddComponent(request, new ProjectileSpawnRequestComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), step.ShotDamage, step.ShotSpeed, Faction.Enemy));
            }
        }

        private static void Emit(World world, Entity source, string actionId, Vector2 position, Vector2 direction, float magnitude)
        {
            var request = world.CreateEntity();
            world.AddComponent(request, new BossActionRequestComponent(source.Id, actionId, position, direction, magnitude));
        }

        private static float HealthFraction(World world, Entity entity) =>
            world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 1f;

        private static Vector2 Center(World world, Entity entity) =>
            EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);

        private static Vector2 HalfSize(World world, Entity entity) =>
            world.TryGetComponent<ColliderComponent>(entity, out var collider) ? new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f : Vector2.Zero;

        private static Rectangle Inset(Rectangle bounds, Vector2 half)
        {
            int x = (int)MathF.Ceiling(half.X) + 8, y = (int)MathF.Ceiling(half.Y) + 8;
            var inner = new Rectangle(bounds.X + x, bounds.Y + y, Math.Max(1, bounds.Width - 2 * x), Math.Max(1, bounds.Height - 2 * y));
            return inner;
        }

        private static Vector2 Clamp(Vector2 point, Rectangle bounds) =>
            new Vector2(MathHelper.Clamp(point.X, bounds.Left, bounds.Right), MathHelper.Clamp(point.Y, bounds.Top, bounds.Bottom));

        private static bool InsideBounds(World world, Entity entity, Rectangle bounds, Vector2 center)
        {
            Rectangle inner = Inset(bounds, HalfSize(world, entity));
            inner.Inflate(2, 2);
            return inner.Contains(center);
        }
    }

    /// <summary>Emits a boss action request every <see cref="PeriodicBossActionComponent.Interval"/> seconds.</summary>
    public class PeriodicBossActionSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public PeriodicBossActionSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<PeriodicBossActionComponent, PositionComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var periodic = world.GetComponent<PeriodicBossActionComponent>(entity);
                periodic.Timer -= deltaTime;
                if (periodic.Timer <= 0f)
                {
                    periodic.Timer += Math.Max(.1f, periodic.Interval);
                    Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    Vector2 direction = TargetPoint.TryResolve(world, entity, out var target) && (target - self).LengthSquared() > .0001f
                        ? Vector2.Normalize(target - self) : Vector2.UnitX;
                    var request = world.CreateEntity();
                    world.AddComponent(request, new BossActionRequestComponent(entity.Id, periodic.ActionId, self, direction, periodic.Magnitude));
                }
                world.AddComponent(entity, periodic);
            }
        }
    }

    /// <summary>Resizes the collider around its center as health changes (see <see cref="ScaleWithHealthComponent"/>).</summary>
    public class ScaleWithHealthSystem
    {
        public void Update(World world)
        {
            foreach (var entity in world.Query<ScaleWithHealthComponent, StatsComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var scaling = world.GetComponent<ScaleWithHealthComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);
                float fraction = stats.MaxHealth > 0f ? MathHelper.Clamp(stats.Health / stats.MaxHealth, 0f, 1f) : 1f;
                float scale = MathHelper.Lerp(scaling.MinScale, 1f, fraction);
                var collider = world.GetComponent<ColliderComponent>(entity);
                int width = Math.Max(1, (int)MathF.Round(scaling.BaseSize.X * scale));
                int height = Math.Max(1, (int)MathF.Round(scaling.BaseSize.Y * scale));
                scaling.Scale = scale;
                world.AddComponent(entity, scaling);
                if (collider.Bounds.Width == width && collider.Bounds.Height == height) continue;
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = position.Value + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
                collider.Bounds = new Rectangle(collider.Bounds.X, collider.Bounds.Y, width, height);
                position.Value = center - new Vector2(width, height) * .5f;
                world.AddComponent(entity, collider);
                world.AddComponent(entity, position);
            }
        }
    }
}
