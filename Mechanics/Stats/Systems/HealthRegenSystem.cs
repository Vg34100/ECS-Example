using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Stats.Systems
{
    /// <summary>Runs <see cref="HealthRegenComponent"/>: after a quiet spell without damage, health creeps back up.</summary>
    public class HealthRegenSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public HealthRegenSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f || (_isSuspended != null && _isSuspended(world))) return;
            foreach (var entity in world.Query<HealthRegenComponent, StatsComponent>().ToList())
            {
                var regen = world.GetComponent<HealthRegenComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);
                if (stats.IsDead) continue;
                Step(ref regen, ref stats, deltaTime);
                world.AddComponent(entity, regen);
                world.AddComponent(entity, stats);
            }
        }

        /// <summary>One step (pure, for tests).</summary>
        public static void Step(ref HealthRegenComponent regen, ref StatsComponent stats, float deltaTime)
        {
            if (regen.LastHealth >= 0f && stats.Health < regen.LastHealth - .0001f) regen.Waited = 0f;
            else regen.Waited += deltaTime;
            if (regen.Waited >= regen.Delay && stats.Health < stats.MaxHealth)
                stats.Health = Math.Min(stats.MaxHealth, stats.Health + stats.MaxHealth * regen.FractionPerSecond * deltaTime);
            regen.LastHealth = stats.Health;
        }
    }
}
