using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;

namespace ECS_Base.Mechanics.Navigation.Systems
{
    /// <summary>
    /// Post-processes velocity that other systems chose (e.g. boss dashes): fast movers slide along
    /// walls instead of stopping dead; slow movers take a short routed step toward their target.
    /// </summary>
    public class NavigationAssistSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public NavigationAssistSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            if (!NavigationFieldSystem.TryGetField(world, out var field)) return;

            foreach (var entity in world.Query<NavigationAssistComponent, PositionComponent, VelocityComponent>())
            {
                var assist = world.GetComponent<NavigationAssistComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                float speedSq = velocity.Value.LengthSquared();
                if (speedSq <= 0.01f) continue;

                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float radius = EntityBounds.Radius(world, entity);
                bool hasTarget = TargetPoint.TryResolve(world, entity, out Vector2 target);

                if (speedSq > assist.FastSpeed * assist.FastSpeed)
                {
                    float speed = MathF.Sqrt(speedSq);
                    Vector2 tieBreak = hasTarget ? target : self + velocity.Value;
                    velocity.Value = field.AvoidWalls(self, velocity.Value / speed, radius, tieBreak) * speed;
                }
                else if (hasTarget)
                {
                    velocity.Value = field.SteerToward(self, target, velocity.Value, radius) * assist.SlowStepSpeed;
                }
                else continue;

                world.AddComponent(entity, velocity);
            }
        }
    }
}
