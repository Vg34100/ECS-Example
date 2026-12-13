using System.Linq;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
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
        /// <summary>M11: a False Mind clone. It turns and dives into the real Mind (the real one refuses REWRITE).</summary>
        public const string MindClone = "mind-clone";
        /// <summary>M15 RING: a Chorus ring fragment. It leaves the ring's shield and dives into the next fragment.</summary>
        public const string ChorusFragment = "chorus-fragment";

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
                    world.RemoveComponent<StoryNestComponent>(target); // it stops hatching for them
                    world.AddComponent(target, new ArenaAlliedHatcheryComponent(ArenaRewriteTuning.ClusterHatches, .4f));
                    System.Console.WriteLine("[rewrite] egg cluster rewritten: it hatches for you");
                    break;
                case MindClone:
                    StrikeFromClone(world, target);
                    break;
                case ChorusFragment:
                    StrikeFromFragment(world, target);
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

        /// <summary>A rewritten clone: it stops mirroring the Mind and dives at the real body (TickStrikes moves it).</summary>
        private static void StrikeFromClone(World world, Entity clone)
        {
            if (!world.TryGetComponent<ArenaBrainGhostComponent>(clone, out var ghost)) return;
            ghost.Lunged = true; ghost.DashRemaining = 0f; ghost.Remaining = 5f; // the mission moves it now; it never lunges at you
            world.AddComponent(clone, ghost);
            world.RemoveComponent<AttackWindupComponent>(clone);
            world.AddComponent(clone, new ArenaRewriteStrikeComponent(ArenaStrikeKind.MindClone, ghost.BrainId, ArenaRewriteTuning.FragmentStrikeSpeed * .8f));
            System.Console.WriteLine("[rewrite] False Mind clone rewritten: it dives at the real one");
        }

        /// <summary>A rewritten ring fragment: out of the ring's shield, it dives at the nearest fragment still theirs.</summary>
        private static void StrikeFromFragment(World world, Entity fragment)
        {
            int core = world.TryGetComponent<ArenaChorusFragmentComponent>(fragment, out var data) ? data.CoreId : -1;
            world.RemoveComponent<ShieldLinkComponent>(fragment);
            world.RemoveComponent<ArenaChorusFragmentComponent>(fragment);
            world.RemoveComponent<ArenaEnemyComponent>(fragment);
            world.RemoveComponent<ECS_Base.Mechanics.Codex.Components.CodexSubjectComponent>(fragment);
            var target = NearestFragment(world, fragment, core);
            world.AddComponent(fragment, new ArenaRewriteStrikeComponent(ArenaStrikeKind.ChorusFragment, target?.Id ?? core, ArenaRewriteTuning.FragmentStrikeSpeed));
            System.Console.WriteLine("[rewrite] Chorus fragment rewritten: it turns on the ring");
        }

        /// <summary>The hostile fragment of <paramref name="coreId"/>'s ring nearest <paramref name="from"/> (null when none is left).</summary>
        public static Entity NearestFragment(World world, Entity from, int coreId)
        {
            if (!world.TryGetComponent<PositionComponent>(from, out var position)) return null;
            Vector2 self = ArenaWorld.GetCenter(world, from, position.Value);
            Entity best = null; float bestDistance = float.MaxValue;
            foreach (var candidate in world.Query<ArenaChorusFragmentComponent, PositionComponent, StatsComponent>())
            {
                if (candidate == from || world.GetComponent<ArenaChorusFragmentComponent>(candidate).CoreId != coreId) continue;
                var stats = world.GetComponent<StatsComponent>(candidate);
                if (stats.IsDead || stats.Health <= 0f) continue;
                float d = Vector2.DistanceSquared(self, ArenaWorld.GetCenter(world, candidate, world.GetComponent<PositionComponent>(candidate).Value));
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }
            return best;
        }

        /// <summary>
        /// Rewritten pieces fly at their target and are spent on contact (called every live frame). A clone takes
        /// <see cref="ArenaRewriteTuning.CloneStrikeShare"/> of the Mind's max health but never its last point (the kill stays
        /// yours and the boss logic sees a normal death). A fragment breaks the fragment it hits (that one dies like any
        /// fragment) and re-aims if its target is gone first; with no fragment left it shatters on the core's shell.
        /// </summary>
        public static void TickStrikes(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            foreach (var striker in world.Query<ArenaRewriteStrikeComponent, PositionComponent>().ToList())
            {
                var strike = world.GetComponent<ArenaRewriteStrikeComponent>(striker);
                strike.Remaining -= deltaTime;
                var target = EntityLookup.Find(world, strike.TargetId);
                bool targetAlive = target != null && world.HasComponent<PositionComponent>(target) &&
                                   !(world.TryGetComponent<StatsComponent>(target, out var ts) && (ts.IsDead || ts.Health <= 0f));
                if (!targetAlive && strike.Kind == ArenaStrikeKind.ChorusFragment)
                {
                    int core = target != null && world.TryGetComponent<ArenaChorusFragmentComponent>(target, out var gone) ? gone.CoreId : strike.TargetId;
                    var next = NearestFragment(world, striker, core) ?? NearestFragment(world, striker, AnyChorusCore(world));
                    if (next != null) { target = next; strike.TargetId = next.Id; targetAlive = true; }
                }
                var position = world.GetComponent<PositionComponent>(striker);
                Vector2 self = ArenaWorld.GetCenter(world, striker, position.Value);
                if (!targetAlive || strike.Remaining <= 0f) { Spend(world, striker, self); continue; }
                Vector2 goal = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                Vector2 toward = goal - self;
                float distance = toward.Length();
                float reach = Radius(world, striker) + Radius(world, target) * .8f;
                if (distance <= reach)
                {
                    Hit(world, strike.Kind, target);
                    Spend(world, striker, self);
                    continue;
                }
                float step = System.Math.Min(distance, strike.Speed * deltaTime);
                position.Value += toward / distance * step;
                world.AddComponent(striker, position);
                world.AddComponent(striker, strike);
            }
        }

        private static int AnyChorusCore(World world)
        {
            foreach (var core in world.Query<ArenaChorusStateComponent>()) return core.Id;
            return -1;
        }

        private static void Hit(World world, ArenaStrikeKind kind, Entity target)
        {
            if (!world.TryGetComponent<StatsComponent>(target, out var stats)) return;
            if (kind == ArenaStrikeKind.MindClone)
            {
                float damage = System.Math.Min(stats.MaxHealth * ArenaRewriteTuning.CloneStrikeShare, stats.Health - 1f);
                if (damage <= 0f || stats.IsInvulnerable || stats.InvulnerableOverride) return;
                stats.Health -= damage;
                world.AddComponent(target, stats);
                System.Console.WriteLine($"[rewrite] a clone hits the real Mind for {damage:0}");
            }
            else if (world.HasComponent<ArenaChorusFragmentComponent>(target))
            {
                stats.Health = 0f; stats.IsDead = true;
                world.AddComponent(target, stats);
                System.Console.WriteLine("[rewrite] a rewritten fragment breaks another");
            }
            ArenaImpactFeedback.Shake(world, .1f);
            StoryKit.Explosion(.7f);
        }

        private static void Spend(World world, Entity striker, Vector2 center)
        {
            world.TryGetComponent<ArenaVisualComponent>(striker, out var visual);
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = visual.BaseSize.X > 0f ? visual.BaseSize.X * .5f : 16f, Expired = true, Duration = ArenaRewriteTuning.ShatterSeconds,
                Glyph = visual.Glyph, Size = visual.DisplaySize == Vector2.Zero ? visual.BaseSize : visual.DisplaySize, Rotation = visual.Rotation
            });
            world.RemoveEntity(striker);
        }

        private static float Radius(World world, Entity entity) =>
            world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? System.Math.Max(visual.BaseSize.X, visual.BaseSize.Y) * .5f : 14f;

        /// <summary>Rewritten egg clusters hatch their allied Seekers over time (called every live frame).</summary>
        public static void TickHatcheries(World world, Entity player, float deltaTime)
        {
            if (player == null || deltaTime <= 0f) return;
            foreach (var cluster in world.Query<ArenaAlliedHatcheryComponent, PositionComponent>().ToList())
            {
                var hatchery = world.GetComponent<ArenaAlliedHatcheryComponent>(cluster);
                if (hatchery.Remaining <= 0) { world.RemoveComponent<ArenaAlliedHatcheryComponent>(cluster); continue; }
                hatchery.Timer -= deltaTime;
                if (hatchery.Timer <= 0f && world.Query<ArenaHatchlingComponent>().Count() >= ArenaRewriteTuning.ClusterAllyCap)
                    hatchery.Timer = .5f; // full: try again shortly (the screen stays readable)
                else if (hatchery.Timer <= 0f)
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
            world.AddComponent(seeker, new ArenaHatchlingComponent());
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
