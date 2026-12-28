using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Missions
{
    /// <summary>M01 SIGNAL WAKE: sync three pylons while first responders arrive, then reach the exit gate. After the second
    /// pylon NOVA hands REWRITE over and a damaged Chaser waits by pylon 3: one rewrite is needed to finish.
    /// Radio ids: pylon-1, pylon-2 (the handover), rewritten, pylons-done.</summary>
    public sealed class SignalWakeMission : StoryMissionScript
    {
        public static readonly Vector2 ExitPoint = new(1820, 540);
        /// <summary>Where the damaged Chaser waits (just outside pylon 3's ring, on the way in).</summary>
        public static readonly Vector2 WaitingShapePoint = new(1480, 700);
        /// <summary>Pylons synced before NOVA hands REWRITE over.</summary>
        public const int HandoverAfterPylons = 2;
        public const int RewritesNeeded = 1;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Two bulkheads split the ruins into three bays.
            StoryKit.AddWall(world, new Rectangle(580, 24, 48, 380), wall);
            StoryKit.AddWall(world, new Rectangle(580, 676, 48, 380), wall);
            StoryKit.AddWall(world, new Rectangle(1280, 24, 48, 380), wall);
            StoryKit.AddWall(world, new Rectangle(1280, 676, 48, 380), wall);
            StoryKit.AddWall(world, new Rectangle(880, 280, 64, 64), wall);
            StoryKit.AddWall(world, new Rectangle(980, 736, 64, 64), wall);
            StoryKit.AddPylon(world, c, new Vector2(300, 280), 0);
            StoryKit.AddPylon(world, c, new Vector2(930, 540), 1);
            StoryKit.AddPylon(world, c, new Vector2(1600, 800), 2);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, 3);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var s = story;
            var (captured, total) = StoryKit.UpdatePylons(world, new Color(255, 235, 120), beat => StoryRadio.Fire(world, ref s, "pylon-" + beat));
            story = s;
            // The handover (pylon-2's line): REWRITE unlocks and a damaged Chaser waits by pylon 3.
            if (captured >= HandoverAfterPylons && story.Stage == 0)
            {
                story.Stage = 1;
                StoryRewrite.Unlock(ref story);
                StoryRewrite.SpawnHeldShape(world, ArenaEnemyRole.Chaser, WaitingShapePoint, ArenaRewriteTuning.WaitingShapeHealth, caged: false, Color.White);
            }
            if (story.Rewrites >= RewritesNeeded) StoryRadio.Fire(world, ref story, "rewritten");
            bool rewriteDone = story.Rewrites >= RewritesNeeded;
            if (total > 0 && captured >= total && rewriteDone)
            {
                if (!StoryKit.HasExit(world))
                {
                    StoryKit.AddExit(world, ExitPoint);
                    StoryRadio.Fire(world, ref story, "pylons-done");
                }
            }
            else if (StoryKit.LivingEnemies(world) < 4)
            {
                // Steady pressure while capturing: at most four hostiles, sixteen in total.
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 3.2f, 16, n => n % 3 == 0 ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser);
            }
            StoryObjective.Set(world, StoryKit.HasExit(world) ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Capture, captured, Math.Max(1, total));
            return StoryKit.HasExit(world) && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE EXIT GATE").Exit(world);
            bool handedOver = story.Stage > 0 || story.RewriteUnlocked;
            var (captured, total, _) = StoryKit.ZoneProgress(world);
            bool pylonsDone = total > 0 && captured >= total;
            var objective = new MissionObjective(pylonsDone && handedOver ? "REWRITE 1 SHAPE" : "SYNC THE PYLONS");
            if (!pylonsDone) objective.Zones(world, "PYLONS");
            if (handedOver) objective.Counter("REWRITE 1 SHAPE", Math.Min(story.Rewrites, RewritesNeeded), RewritesNeeded);
            return objective;
        }
    }

    /// <summary>M02 DEBRIS RUN: a 3600 px trench with two blast gates (shoot their generators) and a blinking laser. A
    /// Shielder stands in front of each generator (it cannot be hurt while its Shielder lives): shoot the Shielder, or
    /// rewrite it and it escorts you down the trench, in front of you, taking shots (optional).
    /// Radio ids: gate-1-open, gate-2-open (plus area triggers in the data).</summary>
    public sealed partial class DebrisRunMission : StoryMissionScript
    {
        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            foreach (var node in StoryKit.NodeEntities(world, 0)) SpawnGateShielder(world, node);
        }

        /// <summary>A Shielder guarding a generator: it stands between the generator and you (bodyguard side) and shields it.</summary>
        public static Entity SpawnGateShielder(World world, Entity generator)
        {
            Vector2 at = ArenaWorld.GetCenter(world, generator, world.GetComponent<PositionComponent>(generator).Value) + new Vector2(-50f, 0f);
            var shielder = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Shielder, at);
            if (shielder == null) return null;
            if (world.TryGetComponent<EscortAllyComponent>(shielder, out var escort))
            {
                escort.AllyId = generator.Id;
                escort.GuardInFront = true;
                world.AddComponent(shielder, escort);
            }
            world.AddComponent(shielder, new ArenaStoryGateGuardComponent());
            return shielder;
        }

        public static readonly Vector2 LaserStart = new(2074, 204), LaserEnd = new(2074, 516);
        public const float LaserCycle = 3.2f, LaserOn = 1.4f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Slalom barriers.
            StoryKit.AddWall(world, new Rectangle(500, 24, 70, 340), wall);
            StoryKit.AddWall(world, new Rectangle(950, 356, 70, 340), wall);
            // Blast gate 1 and its generator.
            StoryKit.AddWall(world, new Rectangle(1450, 24, 40, 160), wall);
            StoryKit.AddWall(world, new Rectangle(1450, 536, 40, 160), wall);
            StoryKit.AddBlastGate(world, new Rectangle(1450, 184, 40, 352), 1, new Color(255, 130, 90));
            StoryKit.AddNode(world, new Vector2(1380, 110), nodeKind: 0, index: 1, maxHealth: 45f, new Color(255, 110, 90));
            // Laser gap: blinks every 3.2 s (1.4 s on, 0.6 s warning, 1.2 s clear).
            StoryKit.AddWall(world, new Rectangle(2050, 24, 48, 180), wall);
            StoryKit.AddWall(world, new Rectangle(2050, 516, 48, 180), wall);
            StoryKit.AddLaser(world, LaserStart, LaserEnd, LaserCycle, LaserOn, damage: 1f);
            StoryKit.AddWall(world, new Rectangle(2400, 200, 54, 320), wall);
            // Blast gate 2 and its generator.
            StoryKit.AddWall(world, new Rectangle(2900, 24, 40, 140), wall);
            StoryKit.AddWall(world, new Rectangle(2900, 556, 40, 140), wall);
            StoryKit.AddBlastGate(world, new Rectangle(2900, 164, 40, 392), 2, new Color(255, 130, 90));
            StoryKit.AddNode(world, new Vector2(2820, 620), nodeKind: 0, index: 2, maxHealth: 60f, new Color(255, 110, 90));
            StoryKit.AddExit(world, new Vector2(3450, 360));
            BuildDebrisCores(world); // route map: the hidden debris cores (SecretRules.cs)
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.ReachExit, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            foreach (var nodeEntity in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>().ToList())
            {
                var node = world.GetComponent<ArenaStoryDestructibleNodeComponent>(nodeEntity);
                var stats = world.GetComponent<StatsComponent>(nodeEntity);
                if (node.NodeKind != 0 || (!stats.IsDead && stats.Health > 0f)) continue;
                foreach (var gateEntity in world.Query<ArenaStoryBlastGateComponent>().ToList())
                {
                    if (world.GetComponent<ArenaStoryBlastGateComponent>(gateEntity).GateId != node.Index) continue;
                    world.RemoveEntity(gateEntity);
                    StoryKit.Explosion(1.2f);
                    StoryRadio.Fire(world, ref story, $"gate-{node.Index}-open");
                }
            }
            StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, .95f, 40, n => n % 4 == 0 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker);
            bool done = StoryKit.PlayerReachedExit(world);
            StoryObjective.Set(world, CampaignObjectiveType.ReachExit, done ? 1 : 0, 1);
            return done ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            int gates = world.Query<ArenaStoryBlastGateComponent>().Count();
            var objective = new MissionObjective("REACH THE EXIT BEACON").Exit(world);
            return gates > 0 ? objective.Note("BLAST GATES", $"{gates} SHUT", MissionObjective.Warning) : objective;
        }
    }

    /// <summary>M03 RELAY SIEGE: destroy two carrier pods while keeping the relay alive, then hold it for 40 s.
    /// Rewritten drones hunt the attackers (they no longer drain the relay); carriers cannot be rewritten.
    /// Radio ids: relay-damaged / relay-critical (StoryDefense, 50% / 25%), carriers-down, rewrite-cap. Fails when the relay reaches 0%.</summary>
    public sealed class RelaySiegeMission : StoryMissionScript
    {
        public static readonly Vector2 RelayPosition = new(1188, 788);
        public const float HoldSeconds = 40f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Bunker corners around the relay.
            StoryKit.AddWall(world, new Rectangle(1040, 640, 120, 32), wall);
            StoryKit.AddWall(world, new Rectangle(1040, 640, 32, 120), wall);
            StoryKit.AddWall(world, new Rectangle(1240, 640, 120, 32), wall);
            StoryKit.AddWall(world, new Rectangle(1328, 640, 32, 120), wall);
            StoryKit.AddWall(world, new Rectangle(1040, 928, 120, 32), wall);
            StoryKit.AddWall(world, new Rectangle(1040, 840, 32, 120), wall);
            StoryKit.AddWall(world, new Rectangle(1240, 928, 120, 32), wall);
            StoryKit.AddWall(world, new Rectangle(1328, 840, 32, 120), wall);
            StoryKit.AddWall(world, new Rectangle(480, 480, 50, 640), wall);
            StoryKit.AddWall(world, new Rectangle(1870, 480, 50, 640), wall);
            StoryKit.AddCarrierPod(world, new Vector2(580, 420), 0);
            StoryKit.AddCarrierPod(world, new Vector2(1820, 1180), 1);
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            var relay = world.CreateEntity();
            world.AddComponent(relay, new PositionComponent(RelayPosition.X, RelayPosition.Y));
            world.AddComponent(relay, new ArenaStoryRelayComponent(100f));
            world.AddComponent(relay, new ArenaVisualComponent(new Vector2(24), new Color(117, 225, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(relay, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.7f));
            StoryDefense.Mark(world, relay, "RELAY", "relay-damaged", "relay-critical"); // vr3: alarm, edge marker, radio at 50% / 25%
            for (int i = 0; i < 3; i++) SpawnAttacker(world, mission, ref story);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, 2);

        private static bool FinalHold(ArenaStoryComponent story) => story.FinaleCollapseStarted;

        private static void SpawnAttacker(World world, StoryMission mission, ref ArenaStoryComponent story)
        {
            int n = story.Spawned++;
            var role = FinalHold(story)
                ? (n % 4 == 0 ? ArenaEnemyRole.Seeker : n % 3 == 0 ? ArenaEnemyRole.Sprayer : ArenaEnemyRole.Chaser)
                : (n % 5 == 0 ? ArenaEnemyRole.Turret : n % 3 == 0 ? ArenaEnemyRole.Shielder : ArenaEnemyRole.Shooter);
            var spawned = StoryKit.SpawnNearPlayer(world, mission.Sector, role);
            if (spawned != null) world.AddComponent(spawned, new ArenaStoryRelayTargetComponent());
        }

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            story.Remaining -= deltaTime;
            bool alive = true;
            foreach (var relayEntity in world.Query<ArenaStoryRelayComponent, PositionComponent>().ToList())
            {
                var relay = world.GetComponent<ArenaStoryRelayComponent>(relayEntity);
                Vector2 center = world.GetComponent<PositionComponent>(relayEntity).Value + new Vector2(12);
                int nearby = 0;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
                    if (!world.GetComponent<StatsComponent>(enemy).IsDead && Vector2.DistanceSquared(center, world.GetComponent<PositionComponent>(enemy).Value) < 110f * 110f) nearby++;
                relay.Integrity -= nearby * deltaTime * 3.5f;
                if (Vector2.DistanceSquared(StoryKit.PlayerCenter(world), center) <= 75f * 75f)
                {
                    relay.Integrity = Math.Min(100f, relay.Integrity + 15f * deltaTime);
                    relay.PulseTimer -= deltaTime;
                    if (relay.PulseTimer <= 0f) { relay.PulseTimer = .75f; VectorAudioService.PlayUplinkPulse(); }
                }
                if (relay.Integrity <= 0f) alive = false;
                world.AddComponent(relayEntity, relay);
            }
            if (!alive) return StoryUpdate.Fail;

            // Carrier pods keep feeding drones that go for the relay.
            foreach (var carrierEntity in world.Query<ArenaStoryCarrierComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(carrierEntity);
                if (stats.IsDead || stats.Health <= 0f) continue;
                var carrier = world.GetComponent<ArenaStoryCarrierComponent>(carrierEntity);
                carrier.SpawnCooldown -= deltaTime;
                if (carrier.SpawnCooldown <= 0f)
                {
                    carrier.SpawnCooldown = 2.5f;
                    Vector2 podCenter = world.GetComponent<PositionComponent>(carrierEntity).Value + new Vector2(28f, 28f);
                    float angle = WorldRandom.NextFloat(world) * MathF.Tau;
                    var spawned = ArenaRunSystem.SpawnEnemyAt(world, carrier.Index == 0 ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser, podCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 42f);
                    if (spawned != null) world.AddComponent(spawned, new ArenaStoryRelayTargetComponent());
                }
                world.AddComponent(carrierEntity, carrier);
            }

            // The cap, said once: at the first rewrite (or on a timer in the data, if none comes).
            if (story.Rewrites > 0) StoryRadio.Fire(world, ref story, "rewrite-cap");

            int livingCarriers = StoryKit.LivingCarriers(world);
            if (livingCarriers == 0 && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                story.Remaining = HoldSeconds;
                StoryRadio.Fire(world, ref story, "carriers-down");
                StoryKit.Explosion();
            }

            story.SpawnTimer -= deltaTime;
            if (story.SpawnTimer <= 0f)
            {
                story.SpawnTimer = story.FinaleCollapseStarted ? 1.25f : 1.8f;
                if (story.FinaleCollapseStarted || story.Spawned < 60) SpawnAttacker(world, mission, ref story);
            }

            if (story.FinaleCollapseStarted)
                StoryObjective.Set(world, CampaignObjectiveType.Defend, (int)(HoldSeconds - Math.Max(0f, story.Remaining)), (int)HoldSeconds, Math.Max(0f, story.Remaining));
            else
                StoryObjective.Set(world, CampaignObjectiveType.Eliminate, 2 - livingCarriers, 2);
            return story.FinaleCollapseStarted && livingCarriers == 0 && story.Remaining <= 0f ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            float integrity = 100f;
            Entity relayEntity = null;
            foreach (var r in world.Query<ArenaStoryRelayComponent>()) { integrity = world.GetComponent<ArenaStoryRelayComponent>(r).Integrity; relayEntity = r; break; }
            var objective = story.FinaleCollapseStarted
                ? new MissionObjective("HOLD THE RELAY").Bar("HOLD", 1f - Math.Max(0f, story.Remaining) / HoldSeconds, $"{MathF.Ceiling(Math.Max(0f, story.Remaining)):0} s")
                : new MissionObjective("DESTROY THE CARRIERS").Counter("CARRIERS", 2 - StoryKit.LivingCarriers(world), 2);
            var defended = StoryDefense.State(world, relayEntity);
            return objective.Bar(defended.IsUnderAttack ? "RELAY UNDER ATTACK" : "RELAY INTEGRITY", integrity / 100f,
                color: integrity > 50f ? (defended.IsUnderAttack ? MissionObjective.Warning : MissionObjective.Calm) : integrity > 25f ? MissionObjective.Warning : MissionObjective.Danger);
        }
    }

    /// <summary>M04 THE FORK. Route 0 ASSAULT: destroy three sub-cores behind laser gates. Route 1 RESCUE: rewrite six captive
    /// shapes held in cages (a caged captive is still and cannot be shot: only REWRITE frees it). Both end at an
    /// extraction gate. Radio ids: core-1, core-2, cores-done / cages, captives-3, captives-done.</summary>
    public sealed class ForkMission : StoryMissionScript
    {
        public const int Assault = 0, Rescue = 1;
        public static readonly Vector2 ExitPoint = new(3050, 900);
        /// <summary>RESCUE: the six cages, two per bay, and who is held in each.</summary>
        public static readonly Vector2[] Cages =
        {
            new(980, 1250), new(1180, 640), new(1760, 520), new(1960, 1240), new(2560, 1280), new(2760, 620),
        };
        public static readonly ArenaEnemyRole[] Captives =
        {
            ArenaEnemyRole.Chaser, ArenaEnemyRole.Shooter, ArenaEnemyRole.Seeker, ArenaEnemyRole.Tank, ArenaEnemyRole.Sprayer, ArenaEnemyRole.Shooter,
        };
        /// <summary>
        /// Ivory: reads against the magenta walls, the powered-down captives and the cyan of your allies (the first green
        /// was too close to the walls in footage, 2026-12-12).
        /// </summary>
        public static readonly Color CageColor = new(255, 244, 196);
        public static int CaptiveCount => Cages.Length;

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            if (story.Route != Rescue) return;
            for (int i = 0; i < Cages.Length; i++)
                StoryRewrite.SpawnHeldShape(world, Captives[i % Captives.Length], Cages[i], ArenaRewriteTuning.CaptiveHealth, caged: true, CageColor);
        }

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            if (c.Route == Rescue)
            {
                StoryKit.AddWall(world, new Rectangle(700, 300, 50, 600), wall);
                StoryKit.AddWall(world, new Rectangle(1500, 900, 50, 600), wall);
                StoryKit.AddWall(world, new Rectangle(2300, 300, 50, 600), wall);
                // The six cages are spawned with their captives in Start (they are shapes, cleared like enemies).
            }
            else
            {
                StoryKit.AddWall(world, new Rectangle(800, 200, 60, 650), wall);
                StoryKit.AddWall(world, new Rectangle(800, 950, 60, 650), wall);
                StoryKit.AddWall(world, new Rectangle(1600, 200, 60, 600), wall);
                StoryKit.AddWall(world, new Rectangle(1600, 1000, 60, 600), wall);
                StoryKit.AddWall(world, new Rectangle(2300, 400, 60, 1000), wall);
                // Laser gates in the two bulkhead passages, out of phase with each other.
                StoryKit.AddLaser(world, new Vector2(830, 850), new Vector2(830, 950), 2.8f, 1.2f, damage: 1f);
                StoryKit.AddLaser(world, new Vector2(1630, 800), new Vector2(1630, 1000), 2.8f, 1.2f, damage: 1f, phaseOffset: 1.4f);
                StoryKit.AddNode(world, new Vector2(1150, 500), nodeKind: 2, index: 0, maxHealth: 75f, new Color(255, 140, 60), size: 48f);
                StoryKit.AddNode(world, new Vector2(1850, 1300), nodeKind: 2, index: 1, maxHealth: 75f, new Color(255, 140, 60), size: 48f);
                StoryKit.AddNode(world, new Vector2(2550, 700), nodeKind: 2, index: 2, maxHealth: 90f, new Color(255, 140, 60), size: 48f);
            }
        }

        public override CampaignObjectiveComponent CreateObjective(int route) =>
            new(route == Rescue ? CampaignObjectiveType.Capture : CampaignObjectiveType.Eliminate, route == Rescue ? CaptiveCount : 3);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            bool rescue = story.Route == Rescue;
            int done, total;
            if (rescue)
            {
                // Freed = rewritten out of a cage (counted when the rewrite lands, so it holds after the ally wears out).
                done = Math.Min(story.CaptivesFreed, CaptiveCount); total = CaptiveCount;
                if (done >= total / 2) StoryRadio.Fire(world, ref story, "captives-3");
            }
            else
            {
                var (living, all) = StoryKit.Nodes(world, 2);
                done = all - living; total = all;
                if (done >= 1) StoryRadio.Fire(world, ref story, "core-1");
                if (done >= 2) StoryRadio.Fire(world, ref story, "core-2");
            }

            if (total > 0 && done >= total && !StoryKit.HasExit(world))
            {
                StoryKit.AddExit(world, ExitPoint);
                StoryRadio.Fire(world, ref story, rescue ? "captives-done" : "cores-done");
                if (!rescue) StoryKit.Explosion(1.5f);
            }

            StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 1.3f, 25, n => rescue
                ? (n % 3 == 0 ? ArenaEnemyRole.Warder : ArenaEnemyRole.Shielder)
                : (n % 3 == 0 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Sprayer));

            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : rescue ? CampaignObjectiveType.Capture : CampaignObjectiveType.Eliminate, done, Math.Max(1, total));
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE EXTRACTION GATE").Exit(world);
            if (story.Route == Rescue) return new MissionObjective("REWRITE THE CAPTIVES").Counter("CAPTIVES FREED", Math.Min(story.CaptivesFreed, CaptiveCount), CaptiveCount);
            var (living, total) = StoryKit.Nodes(world, 2);
            return new MissionObjective("DESTROY THE SUB-CORES").Counter("SUB-CORES", total - living, total);
        }
    }

    /// <summary>M05 THE WATCHER: break or rewrite two shield pylons, kill the Watcher, then escape the meltdown in 35 s.
    /// A rewritten pylon stops shielding and its beam burns the Watcher (even through the shield). At 50% the Watcher
    /// rebuilds the pylons it lost (rewritten ones stay yours: "whoever writes last").
    /// The Watcher follows THE FORK's route (rescue = tougher, slower; assault = lighter, faster).
    /// Radio ids: shield-down, boss-50, meltdown. Fails when the meltdown timer runs out.</summary>
    public sealed class WatcherMission : StoryMissionScript
    {
        public const float EscapeSeconds = 35f;
        public static readonly Vector2 ExitPoint = new(1200, 240);
        public static readonly Vector2[] PylonPoints = { new(725, 1100), new(1675, 1100) };
        public const float PylonHealth = 85f, RebuiltPylonHealth = 45f;
        public static readonly Color PylonColor = new(255, 90, 140);

        private static Entity AddShieldPylon(World world, int index, float health)
        {
            var pylon = StoryKit.AddNode(world, PylonPoints[index], nodeKind: 3, index: index, maxHealth: health, PylonColor, size: 44f);
            world.AddComponent(pylon, new RewritableComponent(ArenaObjectRewrites.ShieldPylon));
            return pylon;
        }

        /// <summary>Pylons still shielding the Watcher (standing and not rewritten).</summary>
        public static List<Entity> ShieldingPylons(World world) =>
            StoryKit.NodeEntities(world, 3).Where(p => !world.HasComponent<RewrittenObjectComponent>(p)).ToList();

        /// <summary>Rewritten pylons (their beams burn the Watcher).</summary>
        public static List<Entity> RewrittenPylons(World world) =>
            StoryKit.NodeEntities(world, 3).Where(p => world.HasComponent<RewrittenObjectComponent>(p)).ToList();

        /// <summary>The living Watcher, or null.</summary>
        public static Entity Watcher(World world)
        {
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (!stats.IsDead && stats.Health > 0f && world.GetComponent<ArenaBossComponent>(boss).Kind == ArenaBossKind.Eye) return boss;
            }
            return null;
        }

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Octagonal corner bulkheads.
            StoryKit.AddWall(world, new Rectangle(24, 24, 450, 48), wall);
            StoryKit.AddWall(world, new Rectangle(24, 24, 48, 450), wall);
            StoryKit.AddWall(world, new Rectangle(1926, 24, 450, 48), wall);
            StoryKit.AddWall(world, new Rectangle(2328, 24, 48, 450), wall);
            StoryKit.AddWall(world, new Rectangle(24, 1926, 48, 450), wall);
            StoryKit.AddWall(world, new Rectangle(24, 2328, 450, 48), wall);
            StoryKit.AddWall(world, new Rectangle(2328, 1926, 48, 450), wall);
            StoryKit.AddWall(world, new Rectangle(1926, 2328, 450, 48), wall);
            StoryKit.AddWall(world, new Rectangle(680, 700, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1630, 700, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(680, 1500, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1630, 1500, 90, 90), wall);
            for (int i = 0; i < PylonPoints.Length; i++) AddShieldPylon(world, i, PylonHealth);
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => SpawnWatcher(world, story.Route == ForkMission.Rescue);

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public static Entity SpawnWatcher(World world, bool rescueRoute)
        {
            var boss = world.CreateEntity();
            world.AddComponent(boss, new PositionComponent(1200 - 52, 900));
            world.AddComponent(boss, new VelocityComponent());
            world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, 104, 104), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(boss, new StatsComponent(rescueRoute ? 700f : 550f, 1f, 0f, 1f) { IsInvulnerable = true });
            world.AddComponent(boss, new EnemyComponent());
            world.AddComponent(boss, new FactionComponent(Faction.Enemy));
            world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
            world.AddComponent(boss, new DeathDespawnComponent(1f));
            world.AddComponent(boss, new ArenaBossComponent(ArenaBossKind.Eye));
            world.AddComponent(boss, new NavigationAssistComponent());
            world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 58f));
            world.AddComponent(boss, new BossPresentationComponent("THE WATCHER // PHASE 01: SHIELDED"));
            world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(boss, new ArenaVisualComponent(new Vector2(104), new Color(220, 72, 92), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
            world.AddComponent(boss, ArenaBossSystem.CodexSubject(world, ArenaBossKind.Eye, false));
            world.AddComponent(boss, new BossPatternRunnerComponent(rescueRoute
                ? ArenaBossRecipes.WatcherChain("THE WATCHER // STORY", .46f, .42f, .34f, .42f, 1.2f)
                : ArenaBossRecipes.WatcherChain("THE WATCHER // STORY", .24f, .46f, .18f, .46f, .82f), Rectangle.Empty, 1.4f));
            return boss;
        }

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            BurnWithPylonBeams(world, deltaTime);
            int livingPylons = ShieldingPylons(world).Count;
            bool bossAlive = false;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (stats.IsDead || stats.Health <= 0f) continue;
                bossAlive = true;
                stats.IsInvulnerable = livingPylons > 0;
                world.AddComponent(boss, stats);
                if (livingPylons == 0 && !story.FirstEventSent)
                {
                    story.FirstEventSent = true;
                    Rename(world, boss, "THE WATCHER // CORE EXPOSED");
                    StoryRadio.Fire(world, ref story, "shield-down");
                    StoryKit.Explosion(1.2f);
                }
                if (!story.HalfEventSent && stats.HealthPercentage <= .5f)
                {
                    story.HalfEventSent = true;
                    Rename(world, boss, "THE WATCHER // PHASE 02: FRACTURE");
                    // It rebuilds the pylons it lost; the ones you rewrote stay yours.
                    if (RebuildLostPylons(world) > 0) { story.Stage = 1; stats.IsInvulnerable = true; world.AddComponent(boss, stats); }
                    StoryRadio.Fire(world, ref story, "boss-50");
                }
                if (story.Stage == 1 && ShieldingPylons(world).Count == 0)
                {
                    story.Stage = 2;
                    Rename(world, boss, "THE WATCHER // CORE EXPOSED");
                    StoryKit.Explosion(1.2f);
                }
            }

            if (!bossAlive && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                story.FinaleCollapseRemaining = EscapeSeconds;
                StoryRadio.Fire(world, ref story, "meltdown");
                StoryKit.Explosion(2f);
                for (int ring = 0; ring < 3; ring++)
                {
                    var burst = world.CreateEntity();
                    world.AddComponent(burst, new PositionComponent(1200, 900));
                    world.AddComponent(burst, new ArenaDeathRingComponent(18f + ring * 20f, 150f + ring * 55f, new Color(220, 72, 92), 1.1f + ring * .14f));
                }
                StoryKit.AddExit(world, ExitPoint);
            }

            if (story.FinaleCollapseStarted)
            {
                story.FinaleCollapseRemaining -= deltaTime;
                bool escaped = StoryKit.PlayerReachedExit(world);
                StoryObjective.Set(world, CampaignObjectiveType.ReachExit, escaped ? 1 : 0, 1, Math.Max(0f, story.FinaleCollapseRemaining));
                if (escaped) return StoryUpdate.Complete;
                if (story.FinaleCollapseRemaining <= 0f) return StoryUpdate.Fail;
                return StoryUpdate.Continue;
            }
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            return StoryUpdate.Continue;
        }

        /// <summary>Pylon slots with nothing standing in them get a fresh (weaker) pylon. Returns how many.</summary>
        public static int RebuildLostPylons(World world)
        {
            var standing = StoryKit.NodeEntities(world, 3).Select(p => world.GetComponent<ArenaStoryDestructibleNodeComponent>(p).Index).ToHashSet();
            int rebuilt = 0;
            for (int i = 0; i < PylonPoints.Length; i++)
            {
                if (standing.Contains(i)) continue;
                // A destroyed pylon may still be fading out: clear it so the slot holds one pylon.
                foreach (var old in world.Query<ArenaStoryDestructibleNodeComponent>().ToList())
                {
                    var node = world.GetComponent<ArenaStoryDestructibleNodeComponent>(old);
                    if (node.NodeKind == 3 && node.Index == i) world.RemoveEntity(old);
                }
                AddShieldPylon(world, i, RebuiltPylonHealth);
                var burst = world.CreateEntity();
                world.AddComponent(burst, new PositionComponent(PylonPoints[i].X, PylonPoints[i].Y));
                world.AddComponent(burst, new ArenaDeathRingComponent(10f, 60f, PylonColor, .5f));
                rebuilt++;
            }
            return rebuilt;
        }

        /// <summary>
        /// Each rewritten pylon's beam burns the Watcher at <see cref="ArenaRewriteTuning.PylonBeamDamagePerSecond"/>,
        /// shield or not (it is the shield's own power).
        /// </summary>
        public static void BurnWithPylonBeams(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            int beams = RewrittenPylons(world).Count;
            var boss = beams > 0 ? Watcher(world) : null;
            if (boss == null) return;
            var stats = world.GetComponent<StatsComponent>(boss);
            stats.Health = Math.Max(0f, stats.Health - beams * ArenaRewriteTuning.PylonBeamDamagePerSecond * deltaTime);
            if (stats.Health <= 0f) stats.IsDead = true;
            world.AddComponent(boss, stats);
        }

        private static void Rename(World world, Entity boss, string name)
        {
            if (!world.TryGetComponent<BossPresentationComponent>(boss, out var presentation)) return;
            presentation.Name = name;
            world.AddComponent(boss, presentation);
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (story.FinaleCollapseStarted)
                return new MissionObjective("ESCAPE THE MELTDOWN")
                    .Bar("MELTDOWN", Math.Max(0f, story.FinaleCollapseRemaining) / EscapeSeconds, $"{MathF.Ceiling(Math.Max(0f, story.FinaleCollapseRemaining)):0} s", MissionObjective.Warning)
                    .Exit(world);
            int shields = ShieldingPylons(world).Count, total = PylonPoints.Length;
            int beams = RewrittenPylons(world).Count;
            var objective = shields > 0
                ? new MissionObjective("BREAK OR REWRITE THE PYLONS").Counter("PYLONS DOWN", total - shields, total)
                : new MissionObjective("BREAK THE WATCHER");
            return beams > 0 ? objective.Note("PYLON BEAMS", $"{beams} ON THE WATCHER", MissionObjective.Calm) : objective;
        }
    }
}
