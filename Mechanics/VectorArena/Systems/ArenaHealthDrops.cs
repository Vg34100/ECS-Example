using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Pickups.Components;
using ECS_Base.Mechanics.Pickups.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// HEALTH DROPS prototype, Vector side (rules and numbers: <see cref="ArenaHealthDropTuning"/>; generic pickup:
    /// <see cref="TimedPickupSystem"/>). <see cref="OnEnemyKilled"/> is called by ArenaDeathSystem for each player kill;
    /// <see cref="ArenaHealthDropSystem"/> watches for a boss going down and steps the capsules.
    /// </summary>
    public static class ArenaHealthDrops
    {
        /// <summary>
        /// On for this run: never in Story; the sandbox FEATURES row while the sandbox is active; else the run's mode
        /// (<see cref="ArenaModeDefinition.HealthDrops"/>: ARCADE and BLITZ, not DAILY or BOSS RUSH), or the forced switch
        /// (scenario key health:on, tests).
        /// </summary>
        public static bool IsOn(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world)) return false;
            bool hasFeatures = ArenaFeatures.TryGet(world, out _, out var features);
            if (ArenaSandboxTools.IsActive(world)) return hasFeatures && features.SandboxHealth;
            if (hasFeatures && features.ArcadeHealth) return true;
            return ArenaModeRun.TryGet(world, out _, out var mode) && ArenaModes.Get(mode.Mode).HealthDrops;
        }

        /// <summary>Escorts that may drop a capsule.</summary>
        public static bool IsEscort(ArenaEnemyRole role) => role is ArenaEnemyRole.Shielder or ArenaEnemyRole.Warder;

        /// <summary>The drop chance for a killed enemy (0 for anything but an elite or escort; bosses drop through the boss rule).</summary>
        public static float DropChance(World world, Entity enemy, ArenaEnemyRole role)
        {
            if (world.HasComponent<ArenaBossComponent>(enemy)) return 0f;
            float chance = 0f;
            if (world.HasComponent<ArenaEliteComponent>(enemy)) chance = Math.Max(chance, ArenaHealthDropTuning.EliteChance);
            if (IsEscort(role)) chance = Math.Max(chance, ArenaHealthDropTuning.EscortChance);
            return chance;
        }

        /// <summary>A player kill (not a self-destruct): maybe a capsule where it died.</summary>
        public static void OnEnemyKilled(World world, Entity enemy, Vector2 center, ArenaEnemyRole role)
        {
            if (!IsOn(world)) return;
            float chance = DropChance(world, enemy, role);
            if (chance <= 0f) return;
            var state = State(world, out var holder);
            if (state.SinceDrop < ArenaEndlessScaling.HealthDropGap(world, ArenaVoltageRun.TryGetRun(world, out _, out var dropRun) ? dropRun.Wave : 0) || Count(world) >= ArenaHealthDropTuning.MaxOnField) return;
            if (WorldRandom.Get(world).NextDouble() >= chance) return;
            Spawn(world, center, role.ToString().ToLowerInvariant());
            state = world.GetComponent<ArenaHealthDropStateComponent>(holder);
            state.SinceDrop = 0f;
            world.AddComponent(holder, state);
        }

        /// <summary>Puts a capsule at <paramref name="center"/> (pulled inside the arena).</summary>
        public static Entity Spawn(World world, Vector2 center, string reason)
        {
            Rectangle bounds = ArenaWorld.NavigationBounds(world);
            const float margin = 30f;
            if (bounds.Width > margin * 2 && bounds.Height > margin * 2)
                center = new Vector2(MathHelper.Clamp(center.X, bounds.Left + margin, bounds.Right - margin), MathHelper.Clamp(center.Y, bounds.Top + margin, bounds.Bottom - margin));
            var pickup = world.CreateEntity();
            world.AddComponent(pickup, new PositionComponent(center.X, center.Y));
            world.AddComponent(pickup, new TimedPickupComponent(ArenaHealthDropTuning.Lifetime, ArenaHealthDropTuning.WarnSeconds,
                ArenaHealthDropTuning.MagnetRadius, ArenaHealthDropTuning.MagnetSpeed, ArenaHealthDropTuning.CollectRadius));
            world.AddComponent(pickup, new HealPickupComponent(ArenaHealthDropTuning.HealAmount, ArenaHealthDropTuning.HealMaxShare));
            var state = State(world, out var holder);
            state.Dropped++;
            world.AddComponent(holder, state);
            Console.WriteLine($"[health] drop ({reason}) at {center.X:0},{center.Y:0}");
            return pickup;
        }

        /// <summary>Capsules in the world.</summary>
        public static int Count(World world) => world.Query<HealPickupComponent, TimedPickupComponent>().Count();

        internal static ArenaHealthDropStateComponent State(World world, out Entity holder)
        {
            foreach (var entity in world.Query<ArenaHealthDropStateComponent>())
            {
                holder = entity;
                return world.GetComponent<ArenaHealthDropStateComponent>(entity);
            }
            holder = world.CreateEntity();
            // A fresh run may drop at once (the gap is between drops).
            var state = new ArenaHealthDropStateComponent { SinceDrop = ArenaHealthDropTuning.MinSecondsBetweenDrops };
            world.AddComponent(holder, state);
            return state;
        }

        internal static void RemoveAll(World world)
        {
            foreach (var pickup in world.Query<HealPickupComponent, TimedPickupComponent>().ToList()) world.RemoveEntity(pickup);
        }
    }

    /// <summary>
    /// HEALTH DROPS each frame of live play: off (or Story) clears every capsule; a boss gone since last frame leaves one;
    /// capsules age, drift to a hurt ship and heal it (popup "+1 HP"). Runs after ArenaBossSystem.
    /// </summary>
    public class ArenaHealthDropSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (!ArenaHealthDrops.IsOn(world))
            {
                if (ArenaHealthDrops.Count(world) > 0) ArenaHealthDrops.RemoveAll(world);
                return;
            }
            if (deltaTime <= 0f || ArenaEnemyAi.IsSuspended(world) || ArenaRunSystem.IsGameOver(world)) return;
            var state = ArenaHealthDrops.State(world, out var holder);
            state.SinceDrop += deltaTime;
            bool bossUp = false;
            foreach (var boss in world.Query<ArenaBossComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(boss, out var stats) && stats.IsDead) continue;
                bossUp = true;
                state.BossCenter = ArenaWorld.GetCenter(world, boss, world.GetComponent<PositionComponent>(boss).Value);
                break;
            }
            bool bossDown = state.BossWasUp && !bossUp && ArenaHealthDropTuning.BossAlwaysDrops;
            state.BossWasUp = bossUp;
            world.AddComponent(holder, state);
            if (bossDown) ArenaHealthDrops.Spawn(world, state.BossCenter, "boss");

            foreach (var player in world.Query<PlayerComponent, PositionComponent>().ToList())
                if (!world.HasComponent<PickupCollectorComponent>(player)) world.AddComponent(player, new PickupCollectorComponent());
            float healScale = ArenaVoltageRun.Stat(world, ArenaVoltageStats.HealScale, 1f);
            var events = TimedPickupSystem.Step(world, deltaTime, (w, e) => ArenaWorld.GetCenter(w, e, w.GetComponent<PositionComponent>(e).Value), healScale);
            if (events.Count == 0) return;
            state = world.GetComponent<ArenaHealthDropStateComponent>(holder);
            foreach (var pickupEvent in events)
            {
                if (pickupEvent.Expired) { state.Expired++; Console.WriteLine("[health] capsule expired"); continue; }
                state.Collected++;
                string amount = pickupEvent.Healed >= .95f ? $"+{MathF.Round(pickupEvent.Healed):0} HP" : $"+{pickupEvent.Healed:0.#} HP";
                ArenaFeatures.Popup(world, pickupEvent.Position + new Vector2(0f, -14f), amount, ArenaHealthDropTuning.Color);
                VectorAudioService.PlayUpgrade();
                Console.WriteLine($"[health] capsule collected, healed {pickupEvent.Healed:0.##}");
            }
            world.AddComponent(holder, state);
        }
    }
}
