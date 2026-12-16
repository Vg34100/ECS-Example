using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Reads a DIVE world's segment state (all no-ops outside a dive).</summary>
    public static class DigDive
    {
        public static bool TryGet(World world, out Entity entity, out DigDiveComponent dive)
        {
            foreach (var e in world.Query<DigDiveComponent>())
            {
                entity = e;
                dive = world.GetComponent<DigDiveComponent>(e);
                return true;
            }
            entity = null;
            dive = default;
            return false;
        }

        public static bool IsDive(World world) => TryGet(world, out _, out _);

        /// <summary>Depth (px) of the segments above this one; 0 outside a dive.</summary>
        public static float DepthOffset(World world) => TryGet(world, out _, out var d) ? d.DepthOffset : 0f;

        /// <summary>Air seconds drained per second in this segment (1 outside a dive).</summary>
        public static float AirDrain(World world) => TryGet(world, out _, out var d) ? d.Tier.AirDrain : 1f;

        public static bool IsLeaving(World world) => TryGet(world, out _, out var d) && d.Leaving;

        /// <summary>What the next segment is built from: everything carried, the run with its air and perks.</summary>
        public static DigDiveState Next(DigDiveState current, DigPlayerComponent player, StatsComponent stats, DigRunComponent run) => new DigDiveState
        {
            Seed = current.Seed,
            Segment = current.Segment + 1,
            Player = player,
            Health = stats.Health,
            MaxHealth = stats.MaxHealth,
            Run = run,
            SeenCallouts = current.SeenCallouts ?? new System.Collections.Generic.HashSet<string>(),
        };
    }

    /// <summary>
    /// A DIVE segment's rules each frame: pickups (fuel canisters, bomb charges) and the drop. Falling out of the
    /// bottom through the drop shaft asks the host for the next segment (prefetched while this one was played) with
    /// everything carried. Runs before DigRunSystem, so the run never reads the drop as falling into the void.
    /// </summary>
    public class DigDiveSystem
    {
        private readonly IDigHost _host;

        public DigDiveSystem(IDigHost host) { _host = host; }

        public void Update(World world, float deltaTime)
        {
            if (!DigDive.TryGet(world, out var diveEntity, out var dive) || dive.Leaving) return;
            if (!DigWorldUtils.TryGetRun(world, out _, out var run) || run.Ended) return;
            if (DigFlowSystem.BlocksGameplay(world)) return;
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>())
            {
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                DigShiftSystem.CollectPickups(world, e, bounds);
                if (bounds.Bottom < map.Height - DigDiveRules.DropTriggerFromBottom) return; // feet: the map edge below is solid to the mover
                var player = world.GetComponent<DigPlayerComponent>(e);
                var stats = world.GetComponent<StatsComponent>(e);
                if (stats.Health <= 0f) return;
                run.MaxDepth = Math.Max(run.MaxDepth, dive.DepthOffset + DigDiveRules.SegmentDepthPixels);
                var next = DigDive.Next(dive.State, player, stats, run);
                dive.Leaving = true;
                world.AddComponent(diveEntity, dive);
                Console.WriteLine($"[dig-dive] drop: segment {next.Segment + 1} depth={DigBiomes.Metres(DigDiveRules.DepthOffset(next.Segment))}m air={run.Oxygen:0} fuel={player.Fuel:0}/{player.FuelMax:0} hp={stats.Health:0.#} t={run.Time:0.0}s");
                _host?.Request(new DigScreenRequest(DigScreen.Run, DigMode.Dive, next.Seed) { Dive = next });
                return;
            }
        }
    }
}
