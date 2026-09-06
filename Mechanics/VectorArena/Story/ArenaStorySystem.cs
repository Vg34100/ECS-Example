using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    public struct ArenaStoryComponent
    {
        public bool Active, AwaitingBriefing, RouteChoice, InRun, Failed;
        public bool FirstEventSent, HalfEventSent, FinaleCollapseStarted;
        public int Mission, Spawned, KillsAtStart;
        public float SpawnTimer, Remaining, Elapsed, FinaleCollapseRemaining, TitleCardRemaining;
    }
    public struct ArenaStoryMenuComponent { }
    public struct ArenaStoryDialogueTextComponent { }
    public struct ArenaStoryObjectiveTextComponent { }
    public struct ArenaStoryTitleTextComponent { }
    public struct ArenaStoryRelayComponent { public float Integrity; public ArenaStoryRelayComponent(float integrity = 100f) { Integrity = integrity; } }
    /// <summary>Static authored geometry, cleared between Story missions and never used by Arcade.</summary>
    public struct ArenaStoryObstacleComponent { }
    /// <summary>Marks siege hostiles that navigate to the relay instead of merely chasing the player.</summary>
    public struct ArenaStoryRelayTargetComponent { }
    public struct ArenaStoryExitBeaconComponent { public float Radius; public ArenaStoryExitBeaconComponent(float radius = 34f) { Radius = radius; } }
    public struct ArenaStoryGateComponent { public float CloseAt; public bool Closed; public ArenaStoryGateComponent(float closeAt) { CloseAt = closeAt; Closed = false; } }
    public struct ArenaStoryPylonComponent { public int Beat; public bool Lit; public ArenaStoryPylonComponent(int beat) { Beat = beat; Lit = false; } }
    /// <summary>Reusable authored mover: debris translates between two positions and changes the open lane.</summary>
    public struct ArenaStoryMovingDebrisComponent
    {
        public Vector2 Start, End;
        public float Period, Phase;
        public ArenaStoryMovingDebrisComponent(Vector2 start, Vector2 end, float period, float phase = 0f) { Start = start; End = end; Period = period; Phase = phase; }
    }
    /// <summary>Non-blocking cyan guide lights that make the current safe vector explicit.</summary>
    public struct ArenaStorySafeRouteComponent
    {
        public Vector2 Start, End;
        public float Period, Phase;
        public ArenaStorySafeRouteComponent(Vector2 start, Vector2 end, float period, float phase = 0f) { Start = start; End = end; Period = period; Phase = phase; }
    }

    /// <summary>VECTOR content layer over reusable campaign state: five short authored pilot missions.</summary>
    public class ArenaStorySystem
    {
        private static readonly string[] Names = { "SIGNAL WAKE", "DEBRIS RUN", "RELAY SIEGE", "THE FORK", "THE WATCHER" };
        private static readonly string[] Briefings =
        {
            "A dead relay is calling from inside the quiet grid. Clear the first responders and bring its signal online.",
            "The route collapses behind you. Keep moving through the debris corridor until the drive stabilizes.",
            "A relay core is exposed. Hold the field while hostile formations test its defenses.",
            "Two vectors open ahead: a dangerous assault lane or a longer rescue lane. Choose your approach.",
            "The source has found you. The Watcher is closing on the relay—break its lock and finish the run."
        };

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (story.InRun && !story.Failed && ArenaRunSystem.IsGameOver(world))
                {
                    bool respawned = false;
                    foreach (var playerEntity in world.Query<PlayerComponent, StoryPlayerStateComponent>())
                    {
                        var playerState = world.GetComponent<StoryPlayerStateComponent>(playerEntity);
                        if (playerState.Lives > 1)
                        {
                            playerState.Lives--;
                            world.AddComponent(playerEntity, playerState);
                            if (world.TryGetComponent<StatsComponent>(playerEntity, out var stats))
                            {
                                stats.Health = stats.MaxHealth;
                                stats.IsDead = false;
                                stats.IsInvulnerable = true;
                                world.AddComponent(playerEntity, stats);
                            }
                            if (world.TryGetComponent<PositionComponent>(playerEntity, out var pos))
                            {
                                pos.Value = playerState.CheckpointPosition;
                                world.AddComponent(playerEntity, pos);
                            }
                            world.AddComponent(playerEntity, new InvulnerabilityComponent(2.5f));
                            foreach (var r in world.Query<ArenaRunComponent>())
                            {
                                var runComp = world.GetComponent<ArenaRunComponent>(r);
                                runComp.IsGameOver = false;
                                world.AddComponent(r, runComp);
                            }
                            StartEventDialogue(world, $"HULL RESTORED // EMERGENCY JUMP. {playerState.Lives} SHIPS REMAINING.");
                            VectorAudioService.PlayHit();
                            respawned = true;
                            break;
                        }
                    }

                    if (!respawned)
                    {
                        EndStoryAsFailed(world);
                        continue;
                    }
                }
                if (!story.Active || story.AwaitingBriefing) continue;
                story.Elapsed += deltaTime;
                story.TitleCardRemaining = Math.Max(0f, story.TitleCardRemaining - deltaTime);
                story.Remaining -= deltaTime;
                if (story.Mission == 0) UpdateSignalWake(world, ref story, deltaTime);
                if (story.Mission == 1) UpdateDebrisRun(world, ref story, deltaTime);
                if (story.Mission == 2 && !UpdateRelay(world, deltaTime, ref story)) { EndStoryAsFailed(world); continue; }
                if (story.Mission != 0)
                {
                    story.SpawnTimer -= deltaTime;
                    if (story.SpawnTimer <= 0f && story.Mission < 4)
                    {
                        SpawnForMission(world, story.Mission, story.Spawned++);
                        story.SpawnTimer = story.Mission == 1 ? .70f : .8f;
                    }
                }
                if (story.Mission == 3 && !story.FirstEventSent) { story.FirstEventSent = true; StartEventDialogue(world, story.RouteChoice ? "RESCUE VECTOR CONFIRMED. Warder formations are protecting the surviving signal." : "ASSAULT VECTOR CONFIRMED. Break through before the lock reforms."); }
                if (story.Mission == 4) UpdateWatcherEvents(world, ref story, deltaTime);
                UpdateObjective(world, entity, story);
                if (MissionComplete(world, story))
                {
                    if (world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) { objective.Complete = true; world.AddComponent(entity, objective); }
                    CompleteMission(world, entity, ref story);
                }
                world.AddComponent(entity, story);
            }
            UpdateStoryText(world);
        }

        public static bool IsActive(World world) => world.Query<ArenaStoryComponent>().Any(e => world.GetComponent<ArenaStoryComponent>(e).Active);
        public static bool IsInStoryRun(World world) => world.Query<ArenaStoryComponent>().Any(e => world.GetComponent<ArenaStoryComponent>(e).InRun);

        /// <summary>Starts a fresh authored pilot from Home without inheriting the Arcade run.</summary>
        public static void OpenPilot(World world)
        {
            ClearStoryBattlefield(world);
            ClearStoryDialogue(world);
            int checkpoint = 0;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                // A completed pilot starts a deliberate replay from Mission 01; otherwise resume the
                // last completed hand-off at its briefing, never in the middle of an arena.
                checkpoint = meta.StoryPilotComplete ? 0 : Math.Clamp(meta.StoryCheckpoint, 0, Names.Length - 1);
                break;
            }
            foreach (var entity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.RouteChoice = false; story.InRun = true; story.Failed = false;
                story.Mission = checkpoint; story.Spawned = 0; story.KillsAtStart = 0; story.SpawnTimer = 0f; story.Remaining = 0f;
                world.AddComponent(entity, story);
            }
            ResetRunAndPlayer(world);
            foreach (var campaignEntity in world.Query<CampaignRunComponent>())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.Active = false; campaign.BriefingOpen = true; campaign.RouteChoiceOpen = false; campaign.RouteChoice = 0; campaign.MissionIndex = checkpoint;
                world.AddComponent(campaignEntity, campaign);
            }
        }

        /// <summary>Retries the current authored mission in-place rather than rebuilding into Arcade.</summary>
        public static void RetryCurrentMission(World world)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!story.InRun) continue;
                story.Failed = false; story.Active = false; story.AwaitingBriefing = false;
                world.AddComponent(entity, story);
            }
            ClearStoryBattlefield(world);
            ResetRunAndPlayer(world, preserveKills: true);
            BeginCurrentMission(world);
        }

        /// <summary>Leaves the pilot cleanly so a later Arcade run reapplies its own selected loadout.</summary>
        public static void ReturnToHome(World world)
        {
            ClearStoryBattlefield(world);
            ClearStoryDialogue(world);
            foreach (var entity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.InRun = false; story.Failed = false; story.Mission = 0; story.RouteChoice = false;
                world.AddComponent(entity, story);
            }
            foreach (var runEntity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                run.IsGameOver = false;
                world.AddComponent(runEntity, run);
            }
        }

        public static void BeginCurrentMission(World world, int routeChoice = 0)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!story.InRun) story.InRun = true;
                story.Active = true; story.AwaitingBriefing = false; story.Failed = false; story.Spawned = 0; story.SpawnTimer = .7f; story.Elapsed = 0f; story.FirstEventSent = false; story.HalfEventSent = false; story.FinaleCollapseStarted = false; story.FinaleCollapseRemaining = -1f; story.TitleCardRemaining = 2.6f;
                if (story.Mission == 3) story.RouteChoice = routeChoice == 1;
                story.KillsAtStart = GetRun(world).Kills;
                story.Remaining = story.Mission == 1 ? 42f : story.Mission == 2 ? 34f : 999f;
                ClearMissionEnvironment(world);
                ConfigureMissionLoadout(world, story);
                BuildMissionArena(world, story);
                world.AddComponent(entity, CreateObjective(story));
                foreach (var player in world.Query<PlayerComponent>())
                {
                    world.AddComponent(player, new StoryPlayerStateComponent(3, new Vector2(472, 262)));
                }
                var sectorCamEntity = world.Query<SectorCameraComponent>().FirstOrDefault();
                if (sectorCamEntity == null) sectorCamEntity = world.CreateEntity();
                world.AddComponent(sectorCamEntity, new SectorCameraComponent(
                    story.Mission == 1 ? CameraFramingMode.PlayerFollow : CameraFramingMode.ArenaLock,
                    new Rectangle(0, 0, story.Mission == 1 ? 1400 : 960, 540)
                ));
                if (story.Mission == 2) SpawnRelay(world);
                if (story.Mission == 4) SpawnWatcher(world);
                foreach (var campaignEntity in world.Query<CampaignRunComponent>())
                {
                    var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                    campaign.Active = true; campaign.BriefingOpen = false; campaign.MissionIndex = story.Mission; campaign.RouteChoice = story.RouteChoice ? 1 : 0;
                    world.AddComponent(campaignEntity, campaign);
                }
                StartDialogue(world, story.Mission);
                world.AddComponent(entity, story);
            }
        }

        private static bool MissionComplete(World world, ArenaStoryComponent story)
        {
            var run = GetRun(world);
            if (story.Mission == 0)
            {
                int captured = 0, total = 0;
                foreach (var pylon in world.Query<UplinkZoneComponent>())
                {
                    total++;
                    if (world.GetComponent<UplinkZoneComponent>(pylon).IsCaptured) captured++;
                }
                return total > 0 && captured >= total;
            }
            if (story.Mission == 1) return PlayerReachedExit(world);
            if (story.Mission == 2) return story.Remaining <= 0f;
            if (story.Mission == 3) return run.Kills - story.KillsAtStart >= (story.RouteChoice ? 16 : 10);
            return story.Mission == 4 && story.FinaleCollapseStarted && story.FinaleCollapseRemaining <= 0f;
        }

        private static CampaignObjectiveComponent CreateObjective(ArenaStoryComponent story) => story.Mission switch
        {
            0 => new CampaignObjectiveComponent(CampaignObjectiveType.Defend, 3),
            1 => new CampaignObjectiveComponent(CampaignObjectiveType.ReachExit, 1, 42f),
            2 => new CampaignObjectiveComponent(CampaignObjectiveType.Defend, 34, 34f),
            3 => new CampaignObjectiveComponent(CampaignObjectiveType.Eliminate, story.RouteChoice ? 16 : 10),
            _ => new CampaignObjectiveComponent(CampaignObjectiveType.Boss, 1)
        };

        private static void UpdateObjective(World world, Entity entity, ArenaStoryComponent story)
        {
            if (!world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) return;
            if (objective.Type == CampaignObjectiveType.Eliminate) objective.Current = GetRun(world).Kills - story.KillsAtStart;
            else if (objective.Type == CampaignObjectiveType.ReachExit) { objective.Current = PlayerReachedExit(world) ? 1 : 0; objective.RemainingSeconds = Math.Max(0f, story.Remaining); }
            else if (objective.Type is CampaignObjectiveType.Survive or CampaignObjectiveType.Defend)
            { objective.Current = Math.Max(0, objective.Required - (int)MathF.Ceiling(story.Remaining)); objective.RemainingSeconds = Math.Max(0f, story.Remaining); }
            else if (objective.Type == CampaignObjectiveType.Boss) objective.Current = MissionComplete(world, story) ? 1 : 0;
            world.AddComponent(entity, objective);
        }

        private static void CompleteMission(World world, Entity entity, ref ArenaStoryComponent story)
        {
            ClearHostiles(world);
            foreach (var relay in world.Query<ArenaStoryRelayComponent>().ToList()) world.RemoveEntity(relay);
            story.Mission++;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.StoryHighestMission = Math.Max(meta.StoryHighestMission, story.Mission);
                meta.StoryCheckpoint = story.Mission >= Names.Length ? 0 : story.Mission;
                if (story.Mission >= Names.Length) meta.StoryPilotComplete = true;
                ArenaMetaSystem.SaveProgress(meta);
                world.AddComponent(metaEntity, meta);
            }
            foreach (var campaignEntity in world.Query<CampaignRunComponent>())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.MissionIndex = story.Mission; campaign.BriefingOpen = true;
                if (story.Mission >= Names.Length) campaign.Active = false;
                world.AddComponent(campaignEntity, campaign);
            }
            if (story.Mission >= Names.Length)
            {
                story.Active = false; story.AwaitingBriefing = false; story.Failed = false;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true; meta.FrontEndScreen = 12; meta.MenuSelection = 0;
                    world.AddComponent(metaEntity, meta);
                }
                return;
            }
            story.AwaitingBriefing = true;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true; meta.FrontEndScreen = 11; meta.MenuSelection = 0;
                world.AddComponent(metaEntity, meta);
            }
        }

        private static void SpawnForMission(World world, int mission, int ordinal)
        {
            int cap = mission == 0 ? 8 : mission == 1 ? 30 : mission == 2 ? 36 : 12;
            if (ordinal >= cap) return;
            ArenaEnemyRole role = mission switch
            {
                0 => ordinal % 3 == 0 ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser,
                1 => ordinal % 4 == 0 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker,
                2 => ordinal % 5 == 0 ? ArenaEnemyRole.Turret : ordinal % 3 == 0 ? ArenaEnemyRole.Shielder : ArenaEnemyRole.Shooter,
                _ => storyRoute(world) ? ordinal % 3 == 0 ? ArenaEnemyRole.Warder : ArenaEnemyRole.Shielder : ordinal % 3 == 0 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Sprayer
            };
            var spawned = ArenaRunSystem.SpawnEnemy(world, new Rectangle(0, 0, 960, 540), role, FindPlayerCenter(world));
            if (mission == 2 && spawned != null) world.AddComponent(spawned, new ArenaStoryRelayTargetComponent());
        }

        private static void UpdateSignalWake(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            int capturedCount = 0;
            int totalPylons = 0;
            foreach (var pylon in world.Query<UplinkZoneComponent, ArenaStoryPylonComponent, ArenaVisualComponent>().ToList())
            {
                totalPylons++;
                var uplink = world.GetComponent<UplinkZoneComponent>(pylon);
                var marker = world.GetComponent<ArenaStoryPylonComponent>(pylon);
                var visual = world.GetComponent<ArenaVisualComponent>(pylon);
                if (uplink.IsCaptured)
                {
                    capturedCount++;
                    if (!marker.Lit)
                    {
                        marker.Lit = true;
                        world.AddComponent(pylon, marker);
                        visual.FillColor = new Color(255, 235, 120);
                        world.AddComponent(pylon, visual);
                        if (marker.Beat == 0) StartEventDialogue(world, "PYLON ALPHA ONLINE! 2 TRANSMISSION NODES REMAINING.");
                        else if (marker.Beat == 1) StartEventDialogue(world, "PYLON BETA SYNCHRONIZED! MOVE TO PYLON GAMMA.");
                        else StartEventDialogue(world, "ALL PYLONS ONLINE! SIGNAL LOCK STABILIZED!");
                    }
                }
            }

            story.SpawnTimer -= deltaTime;
            int activeEnemies = 0;
            foreach (var enemy in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                if (world.GetComponent<ArenaEnemyComponent>(enemy).Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(enemy).IsDead)
                    activeEnemies++;
            }

            // Steady tactical pressure while capturing
            if (capturedCount < totalPylons && activeEnemies < 3 && story.SpawnTimer <= 0f)
            {
                ArenaEnemyRole role = (story.Spawned % 3 == 0) ? ArenaEnemyRole.Chaser : (story.Spawned % 3 == 1) ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Shooter;
                SpawnForMission(world, 0, story.Spawned++);
                story.SpawnTimer = 3.4f;
            }
        }

        private static void UpdateDebrisRun(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            // The corridor is authored around a shifting, visible cyan route: the guide lights
            // and blocking debris use the exact same oscillation rather than a survival timer.
            UpdateMovingDebris(world, story.Elapsed);
            UpdateSafeRouteGuides(world, story.Elapsed);
            foreach (var gateEntity in world.Query<ArenaStoryGateComponent, ArenaVisualComponent>().ToList())
            {
                var gate = world.GetComponent<ArenaStoryGateComponent>(gateEntity);
                if (gate.Closed || story.Elapsed < gate.CloseAt) continue;
                gate.Closed = true; world.AddComponent(gateEntity, gate);
                if (!world.HasComponent<ColliderComponent>(gateEntity) && world.TryGetComponent<ArenaVisualComponent>(gateEntity, out var visual))
                {
                    world.AddComponent(gateEntity, new ColliderComponent(new Rectangle(0, 0, (int)visual.BaseSize.X, (int)visual.BaseSize.Y), ColliderComponent.ColliderType.Static));
                    visual.FillColor = new Color(238, 114, 99); world.AddComponent(gateEntity, visual);
                    StartEventDialogue(world, "DEBRIS GATE CLOSING—STAY ON THE OPEN VECTOR.");
                    VectorAudioService.PlayWarning();
                }
            }
            if (!story.FirstEventSent && story.Elapsed > 3f) { story.FirstEventSent = true; StartEventDialogue(world, "EXIT BEACON ACQUIRED. REACH THE GOLD VECTOR BEFORE THE FIELD CLOSES."); }
        }

        private static void UpdateWatcherEvents(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            bool alive = false;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (!stats.IsDead)
                {
                    alive = true;
                    if (!story.HalfEventSent && stats.HealthPercentage <= .5f)
                    {
                        story.HalfEventSent = true;
                        if (world.TryGetComponent<BossPresentationComponent>(boss, out var presentation))
                        {
                            presentation.Name = "THE WATCHER // PHASE 02: FRACTURE";
                            world.AddComponent(boss, presentation);
                        }
                        StartEventDialogue(world, "PHASE 02 // FRACTURE. WATCHER DASH WINDOWS ARE NOW SHORTER.");
                    }
                }
            }
            if (!alive && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true; story.FinaleCollapseRemaining = 1.35f;
                StartEventDialogue(world, "LOCK BROKEN. WATCH THE SIGNAL COLLAPSE.");
                SpawnCollapse(world, new Vector2(480, 270));
            }
            if (story.FinaleCollapseStarted) story.FinaleCollapseRemaining -= deltaTime;
        }

        private static void SpawnWatcher(World world)
        {
            // The fork remains meaningful through the finale: assault reaches a more exposed,
            // faster Watcher, while rescue stabilizes the relay at the cost of a tougher lock.
            bool rescueRoute = storyRoute(world);
            var boss = world.CreateEntity();
            world.AddComponent(boss, new PositionComponent(428, 36));
            world.AddComponent(boss, new VelocityComponent());
            world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, 104, 104), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(boss, new StatsComponent(rescueRoute ? 610f : 470f, 1f, 0f, 1f));
            world.AddComponent(boss, new EnemyComponent());
            world.AddComponent(boss, new FactionComponent(Faction.Enemy));
            world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
            world.AddComponent(boss, new DeathDespawnComponent(1f));
            world.AddComponent(boss, new ArenaBossComponent(ArenaBossKind.Eye));
            world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 58f));
            world.AddComponent(boss, new BossPhaseComponent(0, 1.4f));
            world.AddComponent(boss, new BossPresentationComponent("THE WATCHER // PHASE 01: LOCK"));
            world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(boss, new ArenaVisualComponent(new Vector2(104), new Color(220, 72, 92), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
            world.AddComponent(boss, new BossPhaseSequenceComponent(
                new[] { "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-recover" },
                rescueRoute ? new[] { .46f, .42f, .34f, .42f, 1.2f } : new[] { .24f, .46f, .18f, .46f, .82f }));
        }

        private static void SpawnRelay(World world)
        {
            var relay = world.CreateEntity();
            world.AddComponent(relay, new PositionComponent(468, 258));
            // Struct default construction bypasses the optional-parameter constructor;
            // initialise explicitly so Relay Siege begins at full integrity.
            world.AddComponent(relay, new ArenaStoryRelayComponent(100f));
            world.AddComponent(relay, new ArenaVisualComponent(new Vector2(24), new Color(117, 225, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(relay, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.7f));
        }

        private static void ConfigureMissionLoadout(World world, ArenaStoryComponent story)
        {
            // Story kits are part of the authored pacing, not the player's persistent Arcade inventory.
            ArenaLoadoutComponent kit = story.Mission switch
            {
                0 => new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Shield),
                1 => new ArenaLoadoutComponent(ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.Lance, ArenaLoadoutAbility.DashBurst),
                2 => new ArenaLoadoutComponent(ArenaLoadoutWeapon.Pulse, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Shield),
                3 when story.RouteChoice => new ArenaLoadoutComponent(ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.Lance, ArenaLoadoutAbility.Freeze),
                3 => new ArenaLoadoutComponent(ArenaLoadoutWeapon.SpreadShot, ArenaLoadoutWeapon.ArcGun, ArenaLoadoutAbility.Bomb),
                _ => new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.BlackHole)
            };
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = 0; weapon.SpreadLevel = 0; weapon.ProjectileDamage = 2f;
                weapon.FireCooldown = 0f; weapon.SecondaryCooldown = 0f; weapon.AbilityCooldown = 0f;
                world.AddComponent(player, weapon);
                world.AddComponent(player, kit);
                world.AddComponent(player, new LoadoutSlotsComponent(kit.Primary.ToString(), kit.Secondary.ToString(), kit.Ability.ToString()));
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience))
                {
                    experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 999999;
                    world.AddComponent(player, experience);
                }
            }
        }

        private static void BuildMissionArena(World world, ArenaStoryComponent story)
        {
            // Each mission remains legible in VECTOR's one-screen arena, but gets an authored
            // silhouette and real collision geometry rather than an endless empty rectangle.
            Color wall = story.Mission switch
            {
                1 => new Color(89, 104, 128),
                2 => new Color(91, 192, 207),
                3 => story.RouteChoice ? new Color(119, 214, 181) : new Color(238, 123, 89),
                4 => new Color(190, 77, 112),
                _ => new Color(91, 129, 157)
            };
            switch (story.Mission)
            {
                case 0: // Wake: a restrained opening split around the relay ruins.
                    AddStoryWall(world, new Rectangle(278, 136, 42, 155), wall);
                    AddStoryWall(world, new Rectangle(640, 248, 42, 155), wall);
                    AddStoryWall(world, new Rectangle(402, 390, 156, 32), wall);
                    AddStoryPylon(world, new Vector2(190, 102), 0);
                    AddStoryPylon(world, new Vector2(750, 146), 1);
                    AddStoryPylon(world, new Vector2(450, 438), 2);
                    break;
                case 1: // Debris Run: staggered chunks form a clear moving corridor.
                    AddStoryWall(world, new Rectangle(112, 78, 230, 46), wall);
                    AddStoryWall(world, new Rectangle(426, 0, 52, 198), wall);
                    AddStoryWall(world, new Rectangle(694, 118, 188, 48), wall);
                    AddStoryWall(world, new Rectangle(150, 354, 210, 52), wall);
                    AddStoryWall(world, new Rectangle(494, 372, 54, 168), wall);
                    AddStoryWall(world, new Rectangle(708, 422, 170, 44), wall);
                    AddStoryGate(world, new Rectangle(362, 278, 42, 134), 8f);
                    AddStoryGate(world, new Rectangle(588, 72, 42, 136), 16f);
                    AddMovingDebris(world, new Rectangle(430, 208, 44, 78), new Vector2(430, 208), new Vector2(430, 302), 4.8f, .15f);
                    AddMovingDebris(world, new Rectangle(610, 258, 48, 92), new Vector2(610, 258), new Vector2(610, 152), 5.6f, .55f);
                    AddSafeRouteGuide(world, new Vector2(474, 286), new Vector2(532, 286), 4.8f, .15f);
                    AddSafeRouteGuide(world, new Vector2(562, 304), new Vector2(604, 246), 5.6f, .55f);
                    AddSafeRouteGuide(world, new Vector2(666, 300), new Vector2(780, 394), 4.2f, .3f);
                    AddHazardLaser(world, new Vector2(370, 140), new Vector2(470, 240), 3.4f, 0.32f, 15f);
                    AddHazardLaser(world, new Vector2(620, 260), new Vector2(700, 380), 4.0f, -0.32f, 15f);
                    AddStoryExit(world, new Vector2(864, 474));
                    break;
                case 2: // Siege: symmetric relay cover, with open attack lanes into the core.
                    AddStoryWall(world, new Rectangle(324, 180, 104, 34), wall);
                    AddStoryWall(world, new Rectangle(532, 180, 104, 34), wall);
                    AddStoryWall(world, new Rectangle(324, 326, 104, 34), wall);
                    AddStoryWall(world, new Rectangle(532, 326, 104, 34), wall);
                    break;
                case 3:
                    if (story.RouteChoice)
                    {
                        AddStoryWall(world, new Rectangle(188, 112, 50, 304), wall);
                        AddStoryWall(world, new Rectangle(722, 112, 50, 304), wall);
                        AddStoryWall(world, new Rectangle(372, 228, 216, 34), wall);
                        AddHazardLaser(world, new Vector2(238, 262), new Vector2(372, 262), 3.0f, 0f, 18f);
                        AddHazardLaser(world, new Vector2(588, 262), new Vector2(722, 262), 3.0f, 0f, 18f);
                    }
                    else
                    {
                        AddStoryWall(world, new Rectangle(196, 186, 240, 38), wall);
                        AddStoryWall(world, new Rectangle(524, 316, 240, 38), wall);
                        AddStoryWall(world, new Rectangle(438, 96, 84, 78), wall);
                        AddHazardLaser(world, new Vector2(438, 250), new Vector2(522, 250), 2.5f, 0.45f, 20f);
                    }
                    break;
                case 4: // Finale: four distant pylons frame an open Watcher arena.
                    AddStoryWall(world, new Rectangle(142, 86, 78, 78), wall);
                    AddStoryWall(world, new Rectangle(742, 86, 78, 78), wall);
                    AddStoryWall(world, new Rectangle(142, 390, 78, 78), wall);
                    AddStoryWall(world, new Rectangle(742, 390, 78, 78), wall);
                    break;
            }
        }

        private static void AddStoryWall(World world, Rectangle bounds, Color color)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new ArenaStoryObstacleComponent());
            world.AddComponent(wall, new PositionComponent(bounds.X, bounds.Y));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, bounds.Width, bounds.Height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), color, Color.Black, 2.5f, ArenaGlyphType.Square));
        }

        private static void AddStoryPylon(World world, Vector2 position, int beat)
        {
            var pylon = world.CreateEntity();
            world.AddComponent(pylon, new ArenaStoryObstacleComponent());
            world.AddComponent(pylon, new ArenaStoryPylonComponent(beat));
            world.AddComponent(pylon, new PositionComponent(position.X, position.Y));
            world.AddComponent(pylon, new UplinkZoneComponent(beat == 0 ? "ALPHA" : beat == 1 ? "BETA" : "GAMMA", radius: 90f, chargeRate: 20f, decayRate: 4.5f));
            world.AddComponent(pylon, new ArenaVisualComponent(new Vector2(30f), new Color(38, 66, 86), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(pylon, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 2.0f));
        }

        private static void AddStoryGate(World world, Rectangle bounds, float closeAt)
        {
            var gate = world.CreateEntity();
            world.AddComponent(gate, new ArenaStoryObstacleComponent());
            world.AddComponent(gate, new ArenaStoryGateComponent(closeAt));
            world.AddComponent(gate, new PositionComponent(bounds.X, bounds.Y));
            world.AddComponent(gate, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), new Color(119, 132, 153), Color.Black, 2f, ArenaGlyphType.Square));
        }

        private static void AddMovingDebris(World world, Rectangle bounds, Vector2 start, Vector2 end, float period, float phase)
        {
            var debris = world.CreateEntity();
            world.AddComponent(debris, new ArenaStoryObstacleComponent());
            world.AddComponent(debris, new ArenaStoryMovingDebrisComponent(start, end, period, phase));
            world.AddComponent(debris, new PositionComponent(start.X, start.Y));
            world.AddComponent(debris, new ColliderComponent(new Rectangle(0, 0, bounds.Width, bounds.Height), ColliderComponent.ColliderType.Static));
            world.AddComponent(debris, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), new Color(130, 149, 174), Color.Black, 2.5f, ArenaGlyphType.Square));
        }

        private static void AddSafeRouteGuide(World world, Vector2 start, Vector2 end, float period, float phase)
        {
            var guide = world.CreateEntity();
            world.AddComponent(guide, new ArenaStoryObstacleComponent());
            world.AddComponent(guide, new ArenaStorySafeRouteComponent(start, end, period, phase));
            world.AddComponent(guide, new PositionComponent(start.X, start.Y));
            world.AddComponent(guide, new ArenaVisualComponent(new Vector2(18f), new Color(116, 232, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(guide, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .17f, pulseFrequency: 2.5f));
        }

        private static void UpdateMovingDebris(World world, float elapsed)
        {
            foreach (var entity in world.Query<ArenaStoryMovingDebrisComponent, PositionComponent>().ToList())
            {
                var mover = world.GetComponent<ArenaStoryMovingDebrisComponent>(entity);
                float t = .5f - .5f * MathF.Cos((elapsed / Math.Max(.1f, mover.Period) + mover.Phase) * MathHelper.TwoPi);
                var position = world.GetComponent<PositionComponent>(entity);
                position.Value = Vector2.Lerp(mover.Start, mover.End, t);
                world.AddComponent(entity, position);
            }
        }

        private static void UpdateSafeRouteGuides(World world, float elapsed)
        {
            foreach (var entity in world.Query<ArenaStorySafeRouteComponent, PositionComponent>().ToList())
            {
                var guide = world.GetComponent<ArenaStorySafeRouteComponent>(entity);
                float t = .5f - .5f * MathF.Cos((elapsed / Math.Max(.1f, guide.Period) + guide.Phase) * MathHelper.TwoPi);
                var position = world.GetComponent<PositionComponent>(entity);
                position.Value = Vector2.Lerp(guide.Start, guide.End, t);
                world.AddComponent(entity, position);
            }
        }

        private static void AddStoryExit(World world, Vector2 center)
        {
            var exit = world.CreateEntity();
            world.AddComponent(exit, new ArenaStoryObstacleComponent());
            world.AddComponent(exit, new ArenaStoryExitBeaconComponent());
            world.AddComponent(exit, new PositionComponent(center.X - 18f, center.Y - 18f));
            world.AddComponent(exit, new ArenaVisualComponent(new Vector2(36f), new Color(255, 215, 112), Color.Black, 2.5f, ArenaGlyphType.Diamond));
            world.AddComponent(exit, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .18f, pulseFrequency: 2.4f));
        }

        private static void AddHazardLaser(World world, Vector2 start, Vector2 end, float cycleDuration = 0f, float sweepSpeed = 0f, float damage = 15f)
        {
            var laser = world.CreateEntity();
            world.AddComponent(laser, new ArenaStoryObstacleComponent());
            world.AddComponent(laser, new HazardLaserComponent(start, end, cycleDuration, sweepSpeed, damage));
        }

        private static bool PlayerReachedExit(World world)
        {
            foreach (var exit in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            foreach (var player in world.Query<PlayerComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(exit);
                Vector2 exitCenter = world.GetComponent<PositionComponent>(exit).Value + new Vector2(18f);
                if (Vector2.DistanceSquared(FindPlayerCenter(world), exitCenter) <= beacon.Radius * beacon.Radius)
                {
                    VectorAudioService.PlayUplinkComplete();
                    return true;
                }
            }
            return false;
        }

        private static void StartEventDialogue(World world, string line)
        {
            ClearStoryDialogue(world);
            var dialogue = world.CreateEntity();
            world.AddComponent(dialogue, new CampaignDialogueSequenceComponent("NOVA // RELAY CONTROL", new[] { line }, new[] { 3.8f }));
            VectorAudioService.PlayRadioChirp();
        }

        private static void SpawnCollapse(World world, Vector2 center)
        {
            for (int ring = 0; ring < 3; ring++)
            {
                var burst = world.CreateEntity();
                world.AddComponent(burst, new PositionComponent(center.X, center.Y));
                world.AddComponent(burst, new ArenaDeathRingComponent(18f + ring * 20f, 150f + ring * 55f, new Color(220, 72, 92), 1.1f + ring * .14f));
            }
        }

        private static void ClearMissionEnvironment(World world)
        {
            foreach (var entity in world.Query<ArenaStoryObstacleComponent>().ToList()) world.RemoveEntity(entity);
            foreach (var entity in world.Query<ArenaStoryRelayComponent>().ToList()) world.RemoveEntity(entity);
        }

        private static void ClearStoryBattlefield(World world)
        {
            ClearMissionEnvironment(world);
            ClearHostiles(world);
            foreach (var entity in world.Query<ArenaPickupComponent>().ToList()) world.RemoveEntity(entity);
            foreach (var entity in world.Query<ArenaProjectileComponent>().ToList()) world.RemoveEntity(entity);
        }

        private static void ResetRunAndPlayer(World world, bool preserveKills = false)
        {
            foreach (var runEntity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                int kills = preserveKills ? run.Kills : 0;
                run = new ArenaRunComponent { Kills = kills };
                world.AddComponent(runEntity, run);
            }
            foreach (var player in world.Query<PlayerComponent, PositionComponent, VelocityComponent, StatsComponent>())
            {
                var position = world.GetComponent<PositionComponent>(player); position.Value = new Vector2(472, 262); world.AddComponent(player, position);
                var velocity = world.GetComponent<VelocityComponent>(player); velocity.Value = Vector2.Zero; world.AddComponent(player, velocity);
                var stats = world.GetComponent<StatsComponent>(player); stats.Health = stats.MaxHealth; stats.IsDead = false; stats.IsInvulnerable = false; world.AddComponent(player, stats);
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) { experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 999999; world.AddComponent(player, experience); }
            }
        }

        private static bool UpdateRelay(World world, float deltaTime, ref ArenaStoryComponent story)
        {
            bool alive = true;
            foreach (var relayEntity in world.Query<ArenaStoryRelayComponent, PositionComponent>().ToList())
            {
                var relay = world.GetComponent<ArenaStoryRelayComponent>(relayEntity);
                Vector2 center = world.GetComponent<PositionComponent>(relayEntity).Value + new Vector2(12);
                int nearby = 0;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
                    if (!world.GetComponent<StatsComponent>(enemy).IsDead && Vector2.DistanceSquared(center, world.GetComponent<PositionComponent>(enemy).Value) < 94f * 94f) nearby++;
                relay.Integrity -= nearby * deltaTime * 3.2f;
                bool repairing = false;
                foreach (var player in world.Query<PlayerComponent, PositionComponent>())
                {
                    if (Vector2.DistanceSquared(FindPlayerCenter(world), center) <= 62f * 62f)
                    {
                        relay.Integrity = Math.Min(100f, relay.Integrity + 13f * deltaTime);
                        repairing = true;
                    }
                }
                if (repairing)
                {
                    if (MathF.IEEERemainder(story.Elapsed, 0.7f) < deltaTime)
                    {
                        VectorAudioService.PlayUplinkPulse();
                    }
                }
                if (!story.HalfEventSent && relay.Integrity <= 50f)
                {
                    story.HalfEventSent = true;
                    StartEventDialogue(world, "RELAY AT HALF. STAND INSIDE THE CYAN RING TO REPAIR ITS SIGNAL.");
                    VectorAudioService.PlayWarning();
                }
                if (repairing && !story.FirstEventSent)
                {
                    story.FirstEventSent = true;
                    StartEventDialogue(world, "REPAIR LINK ESTABLISHED. KEEP THE RELAY IN THE FIELD.");
                }
                if (relay.Integrity <= 0f) alive = false;
                world.AddComponent(relayEntity, relay);
            }
            return alive;
        }

        private static void EndStoryAsFailed(World world)
        {
            ClearStoryDialogue(world);
            foreach (var storyEntity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(storyEntity);
                if (!story.InRun) continue;
                story.Active = false; story.AwaitingBriefing = false; story.Failed = true;
                world.AddComponent(storyEntity, story);
            }
            foreach (var runEntity in world.Query<ArenaRunComponent>()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); run.IsGameOver = true; world.AddComponent(runEntity, run); }
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true; meta.FrontEndScreen = 13; meta.MenuSelection = 0;
                world.AddComponent(metaEntity, meta);
            }
        }

        private static void StartDialogue(World world, int mission)
        {
            string[] lines = mission switch
            {
                0 => new[] { "VECTOR, wake up. Move inside each pylon's broadcast ring to synchronize data.", "Hostile first responders inbound—hold your position inside the vector." },
                1 => new[] { "The corridor is collapsing—do not stop moving.", "Drive stability is rising. Keep the pressure off." },
                2 => new[] { "Relay core exposed. Protect it long enough to lock the signal.", "They know what the core can do. Hold the line." },
                3 => new[] { "Two routes. Assault is fast; rescue keeps the signal intact.", "Your vector decides what survives." },
                _ => storyRoute(world)
                    ? new[] { "RESCUE VECTOR CONFIRMED. The relay is with us.", "THE WATCHER // PHASE 01: LOCK. Break it before it reaches the restored signal." }
                    : new[] { "ASSAULT VECTOR CONFIRMED. The lock is moving faster than the signal can track.", "THE WATCHER // PHASE 01: LOCK. Read the dash tell and break it." }
            };
            var dialogue = world.CreateEntity();
            world.AddComponent(dialogue, new CampaignDialogueSequenceComponent("NOVA // RELAY CONTROL", lines, new[] { 3.6f, 3.6f }));
            VectorAudioService.PlayRadioChirp();
        }

        private static void ClearStoryDialogue(World world)
        {
            foreach (var dialogueEntity in world.Query<CampaignDialogueSequenceComponent>())
            {
                var dialogue = world.GetComponent<CampaignDialogueSequenceComponent>(dialogueEntity);
                dialogue.Active = false;
                world.AddComponent(dialogueEntity, dialogue);
            }
        }

        private static void UpdateStoryText(World world)
        {
            string line = string.Empty, speaker = string.Empty;
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
            { var d = world.GetComponent<CampaignDialogueSequenceComponent>(entity); if (d.Active) { speaker = d.Speaker; line = d.Lines[d.LineIndex]; break; } }
            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryDialogueTextComponent>())
            { var text = world.GetComponent<UITextComponent>(textEntity); text.Text = string.IsNullOrEmpty(line) ? string.Empty : $"{speaker}\n{line}"; world.AddComponent(textEntity, text); }
            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryTitleTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(textEntity);
                text.Text = string.Empty;
                foreach (var e in world.Query<ArenaStoryComponent>())
                {
                    var story = world.GetComponent<ArenaStoryComponent>(e);
                    if (!story.Active || story.TitleCardRemaining <= 0f) continue;
                    string objective = story.Mission switch { 0 => "CLEAR THE SIGNAL", 1 => "REACH THE EXIT BEACON", 2 => "DEFEND AND REPAIR THE RELAY", 3 => story.RouteChoice ? "RESCUE VECTOR" : "ASSAULT VECTOR", _ => "BREAK THE WATCHER LOCK" };
                    text.Text = $"MISSION {story.Mission + 1:00} // {Names[story.Mission]}\n{objective}";
                }
                world.AddComponent(textEntity, text);
            }
            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryObjectiveTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(textEntity);
                text.Text = string.Empty;
                foreach (var e in world.Query<ArenaStoryComponent>())
                {
                    var story = world.GetComponent<ArenaStoryComponent>(e);
                    if (!story.Active || story.AwaitingBriefing) continue;
                    text.Text = $"OBJECTIVE // {Names[story.Mission]}";
                    if (world.TryGetComponent<CampaignObjectiveComponent>(e, out var objective))
                    {
                        string progress = objective.Type switch
                        {
                            CampaignObjectiveType.Eliminate => $"{Math.Min(objective.Current, objective.Required)}/{objective.Required}",
                            CampaignObjectiveType.Survive => $"SURVIVE {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.Defend => $"HOLD {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.Boss => objective.Current > 0 ? "LOCK BROKEN" : "ENGAGE",
                            _ => string.Empty
                        };
                        if (!string.IsNullOrEmpty(progress)) text.Text += $"  //  {progress}";
                    }
                }
                int uplinkTotal = 0;
                int uplinkCaptured = 0;
                float currentChargingProgress = -1f;
                Vector2 playerPosCenter = FindPlayerCenter(world);
                foreach (var uplinkEntity in world.Query<UplinkZoneComponent, PositionComponent>())
                {
                    var uplink = world.GetComponent<UplinkZoneComponent>(uplinkEntity);
                    var pos = world.GetComponent<PositionComponent>(uplinkEntity).Value + new Vector2(12f, 12f);
                    uplinkTotal++;
                    if (uplink.IsCaptured) uplinkCaptured++;
                    else if (Vector2.DistanceSquared(playerPosCenter, pos) <= uplink.Radius * uplink.Radius)
                    {
                        currentChargingProgress = uplink.Progress;
                    }
                }

                if (uplinkTotal > 0)
                {
                    text.Text += $"  //  PYLONS: {uplinkCaptured}/{uplinkTotal}";
                    if (currentChargingProgress >= 0f)
                    {
                        text.Text += $" [SYNC: {currentChargingProgress:0}%]";
                    }
                }

                foreach (var relay in world.Query<ArenaStoryRelayComponent>())
                    text.Text += $"  //  RELAY {world.GetComponent<ArenaStoryRelayComponent>(relay).Integrity:0}%";

                foreach (var playerEntity in world.Query<StoryPlayerStateComponent>())
                {
                    var pState = world.GetComponent<StoryPlayerStateComponent>(playerEntity);
                    text.Text += $"  //  SHIPS: {new string('^', Math.Max(0, pState.Lives))}";
                }
                world.AddComponent(textEntity, text);
            }
        }

        private static void ClearHostiles(World world)
        { foreach (var entity in world.Query<ArenaEnemyComponent>().ToList()) if (!world.HasComponent<PlayerComponent>(entity)) world.RemoveEntity(entity); }
        private static ArenaRunComponent GetRun(World world) { foreach (var e in world.Query<ArenaRunComponent>()) return world.GetComponent<ArenaRunComponent>(e); return default; }
        private static Vector2 FindPlayerCenter(World world) { foreach (var e in world.Query<PlayerComponent, PositionComponent>()) return world.GetComponent<PositionComponent>(e).Value + new Vector2(14); return new Vector2(480, 270); }
        private static bool storyRoute(World world) { foreach (var e in world.Query<ArenaStoryComponent>()) return world.GetComponent<ArenaStoryComponent>(e).RouteChoice; return false; }
    }
}
