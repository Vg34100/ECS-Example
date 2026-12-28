using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Stats.Systems
{
    /// <summary>
    /// Hit shields: notices blocked hits (<see cref="StatsComponent.ShieldBlocks"/> went up), grants a short protection,
    /// flags <see cref="HitShieldRechargeComponent.JustBlocked"/> for one update and refills shields over time.
    /// </summary>
    public class HitShieldSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly List<Entity> _owners = new List<Entity>();

        public HitShieldSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            bool suspended = _isSuspended?.Invoke(world) ?? false;
            _owners.Clear();
            foreach (var entity in world.Query<HitShieldRechargeComponent, StatsComponent>()) _owners.Add(entity);
            foreach (var entity in _owners)
            {
                var recharge = world.GetComponent<HitShieldRechargeComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);
                recharge.JustBlocked = stats.ShieldBlocks != recharge.SeenBlocks;
                if (recharge.JustBlocked)
                {
                    recharge.SeenBlocks = stats.ShieldBlocks;
                    recharge.Timer = 0f;
                    if (recharge.BlockInvulnerable > 0f) InvulnerabilitySystem.Grant(world, entity, recharge.BlockInvulnerable);
                    stats = world.GetComponent<StatsComponent>(entity);
                }
                if (!suspended && stats.HitShields < recharge.Max && !stats.IsDead)
                {
                    recharge.Timer += deltaTime;
                    if (recharge.Timer >= recharge.Interval)
                    {
                        recharge.Timer = 0f;
                        stats.HitShields++;
                        world.AddComponent(entity, stats);
                    }
                }
                else if (stats.HitShields >= recharge.Max) recharge.Timer = 0f;
                world.AddComponent(entity, recharge);
            }
        }

        /// <summary>Recharge progress 0..1 toward the next shield (1 when full).</summary>
        public static float Progress(in HitShieldRechargeComponent recharge, in StatsComponent stats) =>
            stats.HitShields >= recharge.Max ? 1f : Math.Clamp(recharge.Timer / Math.Max(.01f, recharge.Interval), 0f, 1f);
    }
}
