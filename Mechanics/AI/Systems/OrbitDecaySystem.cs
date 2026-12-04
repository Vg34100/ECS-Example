using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>Slowly spirals orbiters inward (see <see cref="OrbitDecayComponent"/>).</summary>
    public class OrbitDecaySystem
    {
        private readonly Func<World, bool> _isSuspended;
        public OrbitDecaySystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<OrbitDecayComponent, OrbitTargetComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var decay = world.GetComponent<OrbitDecayComponent>(entity);
                var orbit = world.GetComponent<OrbitTargetComponent>(entity);
                if (orbit.PreferredDistance <= decay.MinDistance) continue;
                orbit.PreferredDistance = Math.Max(decay.MinDistance, orbit.PreferredDistance - decay.Rate * deltaTime);
                world.AddComponent(entity, orbit);
            }
        }
    }
}
