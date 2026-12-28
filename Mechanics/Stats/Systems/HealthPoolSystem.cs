using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Stats.Systems
{
    /// <summary>
    /// Writes each <see cref="HealthPoolComponent"/> owner's health as the sum of its living members' health.
    /// MaxHealth sums every member still in the world (living or dead), so removed parts drop out of both.
    /// </summary>
    public class HealthPoolSystem
    {
        public void Update(World world) => Aggregate(world);

        /// <summary>Also callable from a prototype system that wants the pool refreshed at its own point of the frame.</summary>
        public static void Aggregate(World world)
        {
            foreach (var owner in world.Query<HealthPoolComponent, StatsComponent>())
            {
                float total = 0f, maximum = 0f;
                foreach (var member in world.Query<HealthPoolMemberComponent, StatsComponent>())
                {
                    if (world.GetComponent<HealthPoolMemberComponent>(member).OwnerId != owner.Id) continue;
                    var stats = world.GetComponent<StatsComponent>(member);
                    if (!stats.IsDead) total += Math.Max(0f, stats.Health);
                    maximum += stats.MaxHealth;
                }
                var ownerStats = world.GetComponent<StatsComponent>(owner);
                if (world.TryGetComponent<HealthPoolKeepsMaximumComponent>(owner, out var keeps))
                {
                    keeps.Maximum = Math.Max(keeps.Maximum, maximum);
                    world.AddComponent(owner, keeps);
                    maximum = keeps.Maximum;
                }
                ownerStats.MaxHealth = Math.Max(1f, maximum);
                ownerStats.Health = total;
                ownerStats.IsDead = total <= 0f;
                world.AddComponent(owner, ownerStats);
            }
        }
    }
}
