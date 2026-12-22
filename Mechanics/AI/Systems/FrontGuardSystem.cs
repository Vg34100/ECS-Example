using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>Turns each <see cref="FrontGuardComponent"/> toward its target (SeekTarget / override point) at its turn rate.</summary>
    public class FrontGuardSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public FrontGuardSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<FrontGuardComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var guard = world.GetComponent<FrontGuardComponent>(entity);
                if (guard.TurnRate <= 0f || !TargetPoint.TryResolve(world, entity, out var target)) continue;
                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Vector2 want = target - self;
                if (want.LengthSquared() < 1f) continue;
                guard.Facing = RotateToward(guard.Facing, want, guard.TurnRate * deltaTime);
                world.AddComponent(entity, guard);
            }
        }

        public static Vector2 RotateToward(Vector2 current, Vector2 target, float maxRadians)
        {
            if (current.LengthSquared() < 1e-6f) return Vector2.Normalize(target);
            float a = MathF.Atan2(current.Y, current.X);
            float b = MathF.Atan2(target.Y, target.X);
            float diff = MathHelper.WrapAngle(b - a);
            float step = MathHelper.Clamp(diff, -maxRadians, maxRadians);
            float angle = a + step;
            return new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
    }
}
