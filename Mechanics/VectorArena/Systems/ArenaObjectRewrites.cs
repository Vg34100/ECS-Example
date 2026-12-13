using System.Linq;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// What rewriting an object does in VECTOR, by the generic <see cref="RewritableComponent"/>'s effect key (the
    /// generic <see cref="Conversion.Data.ObjectRewrite"/> has already switched its side). Objects never take an ally
    /// slot and never wear out. Act I: shield pylons. Act II: gate generators, hazard lasers, anchor nodes (the last one
    /// is the ANCHOR unit), egg clusters (built now; Act III places them).
    /// </summary>
    public static class ArenaObjectRewrites
    {
        /// <summary>M5: a Watcher shield pylon. It stops shielding, and its beam turns on the Watcher (WatcherMission).</summary>
        public const string ShieldPylon = "shield-pylon";
        /// <summary>A blast gate's generator (a node of kind 0): its gate (same index) opens.</summary>
        public const string Gate = "gate";
        /// <summary>A hazard laser's emitter: the beam is yours (it stops hurting you and burns enemies it crosses).</summary>
        public const string Laser = "laser";
        /// <summary>M9: an anchor node. The floor around it stops falling.</summary>
        public const string Anchor = "anchor";
        /// <summary>M9: the last anchor, the ANCHOR unit itself. The floor holds and the ANCHOR ship unlocks.</summary>
        public const string AnchorUnit = "anchor-unit";
        /// <summary>An egg cluster: it stops hatching for them and hatches a few short-lived Seekers for you.</summary>
        public const string EggCluster = "egg-cluster";

        public static void Apply(World world, Entity caster, Entity target, string effect)
        {
            // Every rewritten object: yours now, so your shots pass it and nothing wears it down.
            world.RemoveComponent<EnemyComponent>(target);
            if (world.TryGetComponent<StatsComponent>(target, out var stats)) { stats.InvulnerableOverride = true; world.AddComponent(target, stats); }
            if (world.TryGetComponent<ArenaVisualComponent>(target, out var visual)) { visual.FillColor = ArenaRewriteTuning.AllyCore; world.AddComponent(target, visual); }
            Burst(world, target);
            switch (effect)
            {
                case ShieldPylon:
                    System.Console.WriteLine("[rewrite] shield pylon rewritten: its beam turns on the Watcher");
                    break;
                case Gate:
                    OpenGate(world, target);
                    break;
                case Laser:
                    if (world.TryGetComponent<HazardLaserComponent>(target, out var laser)) { laser.Rewritten = true; world.AddComponent(target, laser); }
                    System.Console.WriteLine("[rewrite] hazard laser rewritten: it burns enemies now");
                    break;
                case Anchor:
                case AnchorUnit:
                    HoldFloor(world, target);
                    if (effect == AnchorUnit) UnlockShip(world, ArenaShip.Anchor);
                    break;
                case EggCluster:
                    world.AddComponent(target, new ArenaAlliedHatcheryComponent(ArenaRewriteTuning.ClusterHatches, .4f));
                    System.Console.WriteLine("[rewrite] egg cluster rewritten: it hatches for you");
                    break;
            }
        }

        /// <summary>Opens the blast gate whose id is the generator's index (the generator stays, yours).</summary>
        public static int OpenGate(World world, Entity generator)
        {
            if (!world.TryGetComponent<ArenaStoryDestructibleNodeComponent>(generator, out var node)) return 0;
            int opened = 0;
            foreach (var gate in world.Query<ArenaStoryBlastGateComponent>().ToList())
            {
                if (world.GetComponent<ArenaStoryBlastGateComponent>(gate).GateId != node.Index) continue;
                world.RemoveEntity(gate);
                opened++;
            }
            if (opened > 0) { StoryKit.Explosion(1.2f); System.Console.WriteLine($"[rewrite] gate generator rewritten: gate {node.Index} opens"); }
            return opened;
        }

        /// <summary>The floor sections around an anchor stop falling (<see cref="ArenaRewriteTuning.AnchorHoldTiles"/>).</summary>
        public static int HoldFloor(World world, Entity anchor)
        {
            if (!world.TryGetComponent<PositionComponent>(anchor, out var position)) return 0;
            Vector2 center = ArenaWorld.GetCenter(world, anchor, position.Value);
            int held = CollapsingFloorSystem.Hold(world, center, (ArenaRewriteTuning.AnchorHoldTiles + .5f) * CollapseMission.TileSize);
            System.Console.WriteLine($"[rewrite] anchor rewritten: {held} floor section(s) will not fall");
            return held;
        }

        /// <summary>A captured unit came back: its ship unlocks (saved at once) and the Story notes it for the radio.</summary>
        public static bool UnlockShip(World world, ArenaShip ship)
        {
            bool first = ArenaShipProgress.Unlock(ship);
            System.Console.WriteLine($"[ship] {ship} {(first ? "unlocked" : "already unlocked")}");
            if (ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story))
            {
                story.ShipUnlocked |= 1 << (int)ship;
                world.AddComponent(storyEntity, story);
            }
            return first;
        }

        /// <summary>Rewritten egg clusters hatch their allied Seekers over time (called every live frame).</summary>
        public static void TickHatcheries(World world, Entity player, float deltaTime)
        {
            if (player == null || deltaTime <= 0f) return;
            foreach (var cluster in world.Query<ArenaAlliedHatcheryComponent, PositionComponent>().ToList())
            {
                var hatchery = world.GetComponent<ArenaAlliedHatcheryComponent>(cluster);
                if (hatchery.Remaining <= 0) { world.RemoveComponent<ArenaAlliedHatcheryComponent>(cluster); continue; }
                hatchery.Timer -= deltaTime;
                if (hatchery.Timer <= 0f)
                {
                    hatchery.Timer = ArenaRewriteTuning.ClusterHatchInterval;
                    hatchery.Remaining--;
                    Hatch(world, player, ArenaWorld.GetCenter(world, cluster, world.GetComponent<PositionComponent>(cluster).Value), hatchery.Remaining);
                }
                world.AddComponent(cluster, hatchery);
            }
        }

        /// <summary>One allied Seeker from a rewritten cluster: free (no slot), short-lived.</summary>
        internal static Entity Hatch(World world, Entity player, Vector2 at, int n)
        {
            float angle = n * 2.1f;
            var seeker = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Seeker, at + new Vector2(System.MathF.Cos(angle), System.MathF.Sin(angle)) * 44f);
            if (seeker == null) return null;
            world.AddComponent(seeker, new ArenaNoExperienceDropComponent());
            ArenaRewrite.Convert(world, player, seeker, Conversion.Data.ConversionRoster.NextGroup(world), free: true);
            var stats = world.GetComponent<StatsComponent>(seeker);
            world.AddComponent(seeker, ECS_Base.Mechanics.Stats.Components.HealthDecayComponent.Over(stats.MaxHealth, ArenaRewriteTuning.ClusterAllySeconds));
            return seeker;
        }

        private static void Burst(World world, Entity target)
        {
            if (!world.TryGetComponent<PositionComponent>(target, out var position)) return;
            Vector2 center = ArenaWorld.GetCenter(world, target, position.Value);
            world.TryGetComponent<ArenaVisualComponent>(target, out var visual);
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = visual.BaseSize.X > 0f ? visual.BaseSize.X * .5f : 18f, Expired = false,
                Duration = ArenaRewriteTuning.BurstSeconds, Glyph = visual.Glyph, Size = visual.BaseSize, Rotation = visual.Rotation
            });
        }
    }
}
