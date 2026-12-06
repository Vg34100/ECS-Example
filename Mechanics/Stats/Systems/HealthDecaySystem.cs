using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Stats.Systems
{
    /// <summary>Drains <see cref="HealthDecayComponent"/> entities; at 0 health they are marked dead (their owner removes them).</summary>
    public class HealthDecaySystem
    {
        private readonly Func<World, bool> _isSuspended;
        /// <param name="isSuspended">Prototype gate (menus, pause): the clocks stop while true. GameplayPause is always respected.</param>
        public HealthDecaySystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<HealthDecayComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                if (stats.IsDead) continue;
                stats.Health -= world.GetComponent<HealthDecayComponent>(entity).PerSecond * deltaTime;
                if (stats.Health <= 0f) { stats.Health = 0f; stats.IsDead = true; }
                world.AddComponent(entity, stats);
            }
        }
    }
}
