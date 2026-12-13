using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Debris.Systems;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.Graze.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE general features, per frame: gives the player a grazer (and its bookkeeping) while GRAZE is on, drains
    /// the meter on a hit, counts OVERDRIVE down; drops WRECKAGE for enemies that died this frame (it runs just before
    /// ArenaDeathSystem, which removes them) and clears all wreckage when the feature is off (or in Story).
    /// </summary>
    public class ArenaFeatureSystem
    {
        public void Update(World world, float deltaTime) => Tick(world, deltaTime);

        internal static void Tick(World world, float deltaTime)
        {
            SyncGraze(world, deltaTime);
            if (!ArenaFeatures.IsWreckageOn(world))
            {
                if (world.Query<ArenaWreckageComponent>().Any()) DebrisSystem.Clear(world);
                return;
            }
            foreach (var enemy in world.Query<ArenaEnemyComponent, StatsComponent>().ToList())
            {
                if (!world.GetComponent<StatsComponent>(enemy).IsDead || world.GetComponent<ArenaEnemyComponent>(enemy).IsResolved) continue;
                ArenaFeatures.DropWreckage(world, enemy);
            }
        }

        internal static void SyncGraze(World world, float deltaTime)
        {
            bool on = ArenaFeatures.GrazeMode(world) != ArenaGrazeMode.Off;
            bool live = !ArenaFeatures.IsSuspended(world);
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                bool hasGrazer = world.TryGetComponent<GrazerComponent>(player, out var current);
                if (!on)
                {
                    // Every ship still scores grazes: a grazer without a meter (and none of the meter's bookkeeping).
                    if (!hasGrazer || current.MeterMax > 0f) world.AddComponent(player, ArenaFeatures.ScoreOnlyGrazer());
                    world.RemoveComponent<ArenaGrazeWatchComponent>(player);
                    continue;
                }
                float health = world.TryGetComponent<StatsComponent>(player, out var stats) ? stats.Health : 0f;
                if (!hasGrazer || current.MeterMax <= 0f) world.AddComponent(player, ArenaFeatures.NewGrazer());
                if (!world.TryGetComponent<ArenaGrazeWatchComponent>(player, out var watch))
                {
                    world.AddComponent(player, new ArenaGrazeWatchComponent { LastHealth = health, SinceGraze = 99f });
                    continue;
                }
                if (health < watch.LastHealth - .001f && ArenaGrazeTuning.HitDrain > 0f) GrazeSystem.Drain(world, player, ArenaGrazeTuning.HitDrain);
                watch.LastHealth = health;
                if (live && deltaTime > 0f)
                {
                    watch.SinceGraze += deltaTime;
                    watch.OverdriveLeft = Math.Max(0f, watch.OverdriveLeft - deltaTime);
                    watch.Break = Math.Max(0f, watch.Break - deltaTime / ArenaGrazeTuning.BreakSeconds);
                }
                world.AddComponent(player, watch);
            }
        }
    }
}
