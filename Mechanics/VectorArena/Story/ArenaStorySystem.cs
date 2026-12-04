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
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.Economy.Systems;
using Microsoft.Xna.Framework;

using ECS_Base.Mechanics.Navigation.Components;
namespace ECS_Base.Mechanics.VectorArena.Story
{
    public struct ArenaStoryComponent
    {
        public bool Active, AwaitingBriefing, RouteChoice, InRun, Failed;
        public bool FirstEventSent, HalfEventSent, FinaleCollapseStarted;
        public int Mission, Spawned, KillsAtStart;
        public float SpawnTimer, Remaining, Elapsed, FinaleCollapseRemaining, TitleCardRemaining;

        // Story-exclusive upgrades & currency (kept strictly during the story campaign)
        public int SkillPoints;
        public int ShipHullLevel;        // 0..3: +2 HP per level (base = 6 HP / 3 hearts)
        public int PrimaryFirmwareLevel; // 0..3: +damage, +fire rate
        public int AbilityFirmwareLevel; // 0..3: -cooldown, +power
        public int UnlockedWeaponsMask;  // Bitmask of printed weapons
        public int UnlockedAbilitiesMask;// Bitmask of printed abilities
        public int UnlockedAttachmentsMask; // Bitmask of printed attachments
        public int EquippedAttachment;   // 0: None, 1: Kinetic Thruster, 2: Shield Buffer, 3: Magnet Lens

        // Debrief / results from last completed mission
        public int LastCompletedMission;
        public float LastMissionTime;
        public int LastMissionKills;
        public int LastMissionShipsLeft;
        public int LastMissionEarnedSP;
    }
    public struct ArenaStoryMenuComponent { }
    public struct ArenaStoryDialogueTextComponent { }
    public struct ArenaStoryObjectiveTextComponent { }
    public struct ArenaStoryTitleTextComponent { }
    public struct ArenaStoryRelayComponent
    {
        public float Integrity;
        public float PulseTimer;
        public ArenaStoryRelayComponent(float integrity = 100f) { Integrity = integrity; PulseTimer = 0f; }
    }
    /// <summary>Static authored geometry, cleared between Story missions and never used by Arcade.</summary>
    public struct ArenaStoryObstacleComponent { }
    /// <summary>Marks siege hostiles that navigate to the relay instead of merely chasing the player.</summary>
    public struct ArenaStoryRelayTargetComponent { }
    public struct ArenaStoryExitBeaconComponent { public float Radius; public ArenaStoryExitBeaconComponent(float radius = 65f) { Radius = radius > 0f ? radius : 65f; } }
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
            if (ArenaPauseSystem.IsPaused(world)) return;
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
                            InvulnerabilitySystem.Grant(world, playerEntity, 2.5f);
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
                UpdateMovingDebris(world, story.Elapsed);
                if (story.Mission == 0) UpdateSignalWake(world, ref story, deltaTime);
                if (story.Mission == 1) UpdateDebrisRun(world, ref story, deltaTime);
                if (story.Mission == 2 && !UpdateRelay(world, deltaTime, ref story)) { EndStoryAsFailed(world); continue; }
                if (story.Mission == 3) UpdateForkEvents(world, ref story, deltaTime);
                // Like the relay, fail via EndStoryAsFailed + continue so the stale local `story` copy
                // is not written back over the failure state.
                if (story.Mission == 4 && !UpdateWatcherEvents(world, ref story, deltaTime)) { EndStoryAsFailed(world); continue; }
                if (story.Mission != 0)
                {
                    story.SpawnTimer -= deltaTime;
                    if (story.SpawnTimer <= 0f && story.Mission < 4)
                    {
                        SpawnForMission(world, story.Mission, story.Spawned++);
                        story.SpawnTimer = story.Mission == 1 ? .95f : story.Mission == 2 ? (story.FinaleCollapseStarted ? 1.25f : 1.8f) : 1.3f;
                    }
                }
                UpdateObjective(world, entity, story);
                if (MissionComplete(world, story))
                {
                    if (world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) { objective.Complete = true; world.AddComponent(entity, objective); }
                    CompleteMission(world, entity, ref story);
                }
                world.AddComponent(entity, story);
            }
            UpdateStoryText(world, deltaTime);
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
                if (checkpoint != 0 && VectorSaveService.Story != null && VectorSaveService.Story.HasStoryUpgrades)
                {
                    RestoreUpgrades(ref story);
                }
                else if (checkpoint == 0)
                {
                    story.SkillPoints = 2;
                    story.ShipHullLevel = 0;
                    story.PrimaryFirmwareLevel = 0;
                    story.AbilityFirmwareLevel = 0;
                    story.UnlockedWeaponsMask = (1 << (int)ArenaLoadoutWeapon.SingleShot) | (1 << (int)ArenaLoadoutWeapon.SpreadShot);
                    story.UnlockedAbilitiesMask = (1 << (int)ArenaLoadoutAbility.Bomb);
                    story.UnlockedAttachmentsMask = 0;
                    story.EquippedAttachment = 0;
                }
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
            foreach (var entity in world.Query<SectorCameraComponent>().ToList()) world.RemoveEntity(entity);
            foreach (var p in world.Query<StoryPlayerStateComponent>().ToList()) world.RemoveComponent<StoryPlayerStateComponent>(p);
            foreach (var p in world.Query<PlayerComponent>())
            {
                if (world.TryGetComponent<ArenaExperienceComponent>(p, out var experience))
                {
                    experience.Choosing = false;
                    experience.Current = 0;
                    experience.Level = 0;
                    experience.Required = 6;
                    world.AddComponent(p, experience);
                }
            }
            ArenaBoundaryHelper.CreateBoundaries(world, new Rectangle(0, 0, 960, 540));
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
                story.Remaining = story.Mission == 2 ? 85f : 999f;
                foreach (var runEntity in world.Query<ArenaRunComponent>())
                {
                    var run = world.GetComponent<ArenaRunComponent>(runEntity);
                    run.IsGameOver = false;
                    world.AddComponent(runEntity, run);
                }
                ClearMissionEnvironment(world);
                ConfigureMissionLoadout(world, story);
                BuildMissionArena(world, story);
                world.AddComponent(entity, CreateObjective(story));
                Vector2 playerSpawn = story.Mission switch
                {
                    0 => new Vector2(160, 520),
                    1 => new Vector2(120, 360),
                    2 => new Vector2(1200, 800),
                    3 => story.RouteChoice ? new Vector2(160, 1350) : new Vector2(160, 480),
                    4 => new Vector2(1200, 2150),
                    _ => new Vector2(472, 262)
                };
                Rectangle sectorBounds = story.Mission switch
                {
                    0 => new Rectangle(0, 0, 1920, 1080),
                    1 => new Rectangle(0, 0, 3600, 720),
                    2 => new Rectangle(0, 0, 2400, 1600),
                    3 => new Rectangle(0, 0, 3200, 1800),
                    4 => new Rectangle(0, 0, 2400, 2400),
                    _ => new Rectangle(0, 0, 960, 540)
                };
                ArenaMetaProgressionComponent meta = default;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    break;
                }
                int initialLives = 3;
                foreach (var player in world.Query<PlayerComponent>())
                {
                    world.AddComponent(player, new StoryPlayerStateComponent(initialLives, playerSpawn));
                    if (world.TryGetComponent<PositionComponent>(player, out var pos))
                    {
                        pos.Value = playerSpawn;
                        world.AddComponent(player, pos);
                    }
                    if (world.TryGetComponent<StatsComponent>(player, out var stats))
                    {
                        // MaxHealth comes from ConfigureMissionLoadout (6 HP + 2 per Hull firmware level).
                        // Arcade meta HullLevel used to overwrite it here.
                        stats.Health = stats.MaxHealth;
                        stats.IsDead = false;
                        world.AddComponent(player, stats);
                    }
                }
                var sectorCamEntity = world.Query<SectorCameraComponent>().FirstOrDefault();
                if (sectorCamEntity == null) sectorCamEntity = world.CreateEntity();
                world.AddComponent(sectorCamEntity, new SectorCameraComponent(
                    CameraFramingMode.PlayerFollow,
                    sectorBounds
                ));
                if (story.Mission == 2)
                {
                    SpawnRelay(world);
                    for (int i = 0; i < 3; i++) SpawnForMission(world, 2, story.Spawned++);
                }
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
            if (story.Mission == 0) return PlayerReachedExit(world);
            if (story.Mission == 1) return PlayerReachedExit(world);
            if (story.Mission == 2)
            {
                int livingCarriers = 0;
                foreach (var c in world.Query<ArenaStoryCarrierComponent, StatsComponent>())
                {
                    if (!world.GetComponent<StatsComponent>(c).IsDead && world.GetComponent<StatsComponent>(c).Health > 0f) livingCarriers++;
                }
                return story.FinaleCollapseStarted && livingCarriers == 0 && story.Remaining <= 0f;
            }
            if (story.Mission == 3) return PlayerReachedExit(world);
            return story.Mission == 4 && story.FinaleCollapseStarted && PlayerReachedExit(world);
        }

        private static CampaignObjectiveComponent CreateObjective(ArenaStoryComponent story) => story.Mission switch
        {
            0 => new CampaignObjectiveComponent(CampaignObjectiveType.Defend, 3),
            1 => new CampaignObjectiveComponent(CampaignObjectiveType.ReachExit, 1),
            2 => new CampaignObjectiveComponent(CampaignObjectiveType.Eliminate, 2),
            3 => new CampaignObjectiveComponent(story.RouteChoice ? CampaignObjectiveType.Defend : CampaignObjectiveType.Eliminate, 3),
            _ => new CampaignObjectiveComponent(CampaignObjectiveType.Boss, 1)
        };

        private static void UpdateObjective(World world, Entity entity, ArenaStoryComponent story)
        {
            if (!world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) return;
            if (story.Mission == 0)
            {
                bool hasExit = world.Query<ArenaStoryExitBeaconComponent>().Any();
                if (hasExit)
                {
                    objective.Type = CampaignObjectiveType.ReachExit;
                    objective.Current = PlayerReachedExit(world) ? 1 : 0;
                }
                else
                {
                    int captured = 0;
                    foreach (var p in world.Query<UplinkZoneComponent>()) if (world.GetComponent<UplinkZoneComponent>(p).IsCaptured) captured++;
                    objective.Current = captured;
                }
            }
            else if (story.Mission == 1)
            {
                objective.Current = PlayerReachedExit(world) ? 1 : 0;
            }
            else if (story.Mission == 2)
            {
                if (story.FinaleCollapseStarted)
                {
                    objective.Type = CampaignObjectiveType.Defend;
                    objective.Current = Math.Max(0, 20 - (int)MathF.Ceiling(story.Remaining));
                    objective.RemainingSeconds = Math.Max(0f, story.Remaining);
                }
                else
                {
                    objective.Type = CampaignObjectiveType.Eliminate;
                    int deadCarriers = 2;
                    foreach (var c in world.Query<ArenaStoryCarrierComponent, StatsComponent>())
                    {
                        if (!world.GetComponent<StatsComponent>(c).IsDead && world.GetComponent<StatsComponent>(c).Health > 0f) deadCarriers--;
                    }
                    objective.Current = Math.Max(0, deadCarriers);
                    objective.Required = 2;
                }
            }
            else if (story.Mission == 3)
            {
                bool hasExit = world.Query<ArenaStoryExitBeaconComponent>().Any();
                if (hasExit)
                {
                    objective.Type = CampaignObjectiveType.ReachExit;
                    objective.Current = PlayerReachedExit(world) ? 1 : 0;
                }
                else if (story.RouteChoice)
                {
                    int captured = 0;
                    foreach (var p in world.Query<UplinkZoneComponent>()) if (world.GetComponent<UplinkZoneComponent>(p).IsCaptured) captured++;
                    objective.Current = captured;
                }
                else
                {
                    int deadCores = 3;
                    foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
                    {
                        var comp = world.GetComponent<ArenaStoryDestructibleNodeComponent>(n);
                        var stats = world.GetComponent<StatsComponent>(n);
                        if (comp.NodeKind == 2 && !stats.IsDead && stats.Health > 0f) deadCores--;
                    }
                    objective.Current = Math.Max(0, deadCores);
                }
            }
            else if (story.Mission == 4)
            {
                if (story.FinaleCollapseStarted)
                {
                    objective.Type = CampaignObjectiveType.ReachExit;
                    objective.Current = PlayerReachedExit(world) ? 1 : 0;
                    objective.RemainingSeconds = Math.Max(0f, story.FinaleCollapseRemaining);
                }
                else
                {
                    objective.Current = 0;
                }
            }
            world.AddComponent(entity, objective);
        }

        private static void CompleteMission(World world, Entity entity, ref ArenaStoryComponent story)
        {
            ClearHostiles(world);
            foreach (var relay in world.Query<ArenaStoryRelayComponent>().ToList()) world.RemoveEntity(relay);

            // Calculate Skill Points: 1 base + 1 if lives >= 3 + 1 if fast (time < 150s)
            int earnedSP = 1;
            int remainingLives = 3;
            foreach (var pState in world.Query<StoryPlayerStateComponent>())
            {
                remainingLives = world.GetComponent<StoryPlayerStateComponent>(pState).Lives;
                break;
            }
            if (remainingLives >= 3) earnedSP++;
            if (story.Elapsed < 150f) earnedSP++;

            int completedMissionIndex = story.Mission;
            string completedMissionName = completedMissionIndex < Names.Length ? Names[completedMissionIndex] : "FINAL SECTOR";
            int threatsNeutralized = GetRun(world).Kills - story.KillsAtStart;
            float elapsed = story.Elapsed;

            CurrencyWallet.Earn(ref story.SkillPoints, earnedSP);
            PersistUpgrades(story);
            story.LastCompletedMission = completedMissionIndex;
            story.LastMissionTime = elapsed;
            story.LastMissionKills = threatsNeutralized;
            story.LastMissionShipsLeft = remainingLives;
            story.LastMissionEarnedSP = earnedSP;

            story.Mission++;

            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.StoryHighestMission = Math.Max(meta.StoryHighestMission, story.Mission);
                meta.StoryCheckpoint = story.Mission >= Names.Length ? 0 : story.Mission;
                if (story.Mission >= Names.Length) meta.StoryPilotComplete = true;
                CurrencyWallet.Earn(ref meta.Currency, earnedSP * 10);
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

            story.Active = false;
            story.AwaitingBriefing = true;
            story.Failed = false;

            // Remove sector camera so briefing menu is framed properly
            foreach (var camEntity in world.Query<SectorCameraComponent>().ToList()) world.RemoveEntity(camEntity);
            foreach (var p in world.Query<StoryPlayerStateComponent>().ToList()) world.RemoveComponent<StoryPlayerStateComponent>(p);
            ArenaBoundaryHelper.CreateBoundaries(world, new Rectangle(0, 0, 960, 540));

            // Show Mission Debrief / Results Screen (Screen 14)
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true;
                meta.FrontEndScreen = 14;
                meta.MenuSelection = 0;
                world.AddComponent(metaEntity, meta);
            }

            VectorAudioService.PlayUpgrade();
        }

        private static void SpawnForMission(World world, int mission, int ordinal)
        {
            bool isFinalHold = false;
            foreach (var s in world.Query<ArenaStoryComponent>())
            {
                if (world.GetComponent<ArenaStoryComponent>(s).Mission == 2 && world.GetComponent<ArenaStoryComponent>(s).FinaleCollapseStarted)
                {
                    isFinalHold = true;
                    break;
                }
            }
            int cap = mission == 0 ? 16 : mission == 1 ? 40 : mission == 2 ? 60 : 25;
            if (!isFinalHold && ordinal >= cap) return;
            ArenaEnemyRole role = mission switch
            {
                0 => ordinal % 3 == 0 ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser,
                1 => ordinal % 4 == 0 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker,
                2 => isFinalHold ? (ordinal % 4 == 0 ? ArenaEnemyRole.Seeker : ordinal % 3 == 0 ? ArenaEnemyRole.Sprayer : ArenaEnemyRole.Chaser) : (ordinal % 5 == 0 ? ArenaEnemyRole.Turret : ordinal % 3 == 0 ? ArenaEnemyRole.Shielder : ArenaEnemyRole.Shooter),
                _ => storyRoute(world) ? ordinal % 3 == 0 ? ArenaEnemyRole.Warder : ArenaEnemyRole.Shielder : ordinal % 3 == 0 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Sprayer
            };
            Vector2 playerCenter = FindPlayerCenter(world);
            Rectangle sectorBounds = mission switch
            {
                0 => new Rectangle(0, 0, 1920, 1080),
                1 => new Rectangle(0, 0, 3600, 720),
                2 => new Rectangle(0, 0, 2400, 1600),
                3 => new Rectangle(0, 0, 3200, 1800),
                4 => new Rectangle(0, 0, 2400, 2400),
                _ => new Rectangle(0, 0, 960, 540)
            };

            int spawnBoxW = 900;
            int spawnBoxH = 600;
            int spawnX = Math.Clamp((int)playerCenter.X - spawnBoxW / 2, sectorBounds.Left + 50, Math.Max(sectorBounds.Left + 60, sectorBounds.Right - spawnBoxW - 50));
            int spawnY = Math.Clamp((int)playerCenter.Y - spawnBoxH / 2, sectorBounds.Top + 50, Math.Max(sectorBounds.Top + 60, sectorBounds.Bottom - spawnBoxH - 50));
            Rectangle spawnArena = new Rectangle(spawnX, spawnY, spawnBoxW, spawnBoxH);
            var spawned = ArenaRunSystem.SpawnEnemy(world, spawnArena, role, playerCenter);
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

            if (totalPylons > 0 && capturedCount >= totalPylons)
            {
                if (!world.Query<ArenaStoryExitBeaconComponent>().Any())
                {
                    AddStoryExit(world, new Vector2(1820, 540));
                    StartEventDialogue(world, "ALL PYLONS SYNCHRONIZED! EXTRACTION HYPERGATE UNLOCKED AT EAST PERIMETER!");
                }
            }
            else
            {
                story.SpawnTimer -= deltaTime;
                int activeEnemies = 0;
                foreach (var enemy in world.Query<ArenaEnemyComponent, StatsComponent>())
                {
                    if (world.GetComponent<ArenaEnemyComponent>(enemy).Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(enemy).IsDead)
                        activeEnemies++;
                }

                // Steady tactical pressure while capturing
                if (activeEnemies < 4 && story.SpawnTimer <= 0f)
                {
                    ArenaEnemyRole role = (story.Spawned % 3 == 0) ? ArenaEnemyRole.Chaser : (story.Spawned % 3 == 1) ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Shooter;
                    SpawnForMission(world, 0, story.Spawned++);
                    story.SpawnTimer = 3.2f;
                }
            }
        }

        private static void UpdateDebrisRun(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            Vector2 playerPos = FindPlayerCenter(world);

            if (!story.FirstEventSent && story.Elapsed > 1.2f)
            {
                story.FirstEventSent = true;
                StartEventDialogue(world, "DEBRIS RUN INITIATED. NAVIGATE EAST THROUGH THE TRENCH TO THE GOLD BEACON.");
            }

            // Check if destructible blast gate generators are destroyed
            foreach (var nodeEntity in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>().ToList())
            {
                var node = world.GetComponent<ArenaStoryDestructibleNodeComponent>(nodeEntity);
                if (node.NodeKind == 0) // Gate Generator
                {
                    var stats = world.GetComponent<StatsComponent>(nodeEntity);
                    if (stats.IsDead || stats.Health <= 0f)
                    {
                        // Remove corresponding blast gate
                        foreach (var gateEntity in world.Query<ArenaStoryBlastGateComponent>().ToList())
                        {
                            var gate = world.GetComponent<ArenaStoryBlastGateComponent>(gateEntity);
                            if (gate.GateId == node.Index)
                            {
                                world.RemoveEntity(gateEntity);
                                VectorAudioService.PlayExplosion(1.2f);
                                if (node.Index == 1) StartEventDialogue(world, "BLAST GATE 01 OVERRIDDEN! PATHWAY CLEAR!");
                                else if (node.Index == 2) StartEventDialogue(world, "BLAST GATE 02 DISENGAGED! EXTRACTION BEACON AHEAD!");
                            }
                        }
                    }
                }
            }

            if (!story.HalfEventSent && playerPos.X > 1800f)
            {
                story.HalfEventSent = true;
                StartEventDialogue(world, "HALFWAY POINT REACHED! SECURITY LASERS DETECTED AHEAD—TIME YOUR APPROACH.");
            }

            if (playerPos.X > 3200f && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                StartEventDialogue(world, "EXTRACTION BEACON IN SIGHT! ENTER THE GOLD VECTOR TO ENGAGE HYPERDRIVE.");
            }
        }

        private static void UpdateForkEvents(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            if (story.RouteChoice)
            {
                // Route Beta (Rescue Route): 3 Survivor Uplink Zones
                int captured = 0;
                int total = 0;
                foreach (var uplinkEntity in world.Query<UplinkZoneComponent, ArenaStoryPylonComponent, ArenaVisualComponent>().ToList())
                {
                    total++;
                    var uplink = world.GetComponent<UplinkZoneComponent>(uplinkEntity);
                    var marker = world.GetComponent<ArenaStoryPylonComponent>(uplinkEntity);
                    var visual = world.GetComponent<ArenaVisualComponent>(uplinkEntity);
                    if (uplink.IsCaptured)
                    {
                        captured++;
                        if (!marker.Lit)
                        {
                            marker.Lit = true;
                            world.AddComponent(uplinkEntity, marker);
                            visual.FillColor = new Color(120, 255, 180);
                            world.AddComponent(uplinkEntity, visual);
                            if (marker.Beat == 0) StartEventDialogue(world, "SURVIVOR POD ALPHA SECURED! 2 SIGNALS REMAINING.");
                            else if (marker.Beat == 1) StartEventDialogue(world, "SURVIVOR POD BETA SECURED! MOVE TO POD GAMMA.");
                            else StartEventDialogue(world, "ALL SURVIVORS SECURED! RESCUE MISSION ACCOMPLISHED!");
                        }
                    }
                }

                if (total > 0 && captured >= total)
                {
                    if (!world.Query<ArenaStoryExitBeaconComponent>().Any())
                    {
                        AddStoryExit(world, new Vector2(3050, 900));
                        StartEventDialogue(world, "ALL SURVIVORS ABOARD! EVACUATION SHUTTLE READY AT SECTOR EXIT!");
                    }
                }
            }
            else
            {
                // Route Alpha (Assault Route): 3 Fortress Sub-Cores
                int deadCores = 0;
                int totalCores = 0;
                foreach (var nodeEntity in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>().ToList())
                {
                    var comp = world.GetComponent<ArenaStoryDestructibleNodeComponent>(nodeEntity);
                    if (comp.NodeKind == 2) // Sub-Core
                    {
                        totalCores++;
                        var stats = world.GetComponent<StatsComponent>(nodeEntity);
                        if (stats.IsDead || stats.Health <= 0f)
                        {
                            deadCores++;
                        }
                    }
                }

                if (deadCores >= 1 && !story.FirstEventSent)
                {
                    story.FirstEventSent = true;
                    StartEventDialogue(world, "FORTRESS SUB-CORE DESTROYED! POWER GRID FLUCTUATING.");
                }
                if (deadCores >= 2 && !story.HalfEventSent)
                {
                    story.HalfEventSent = true;
                    StartEventDialogue(world, "SECOND SUB-CORE DOWN! DEFENSE SHIELD COLLAPSE IMMINENT.");
                }

                if (totalCores > 0 && deadCores >= totalCores)
                {
                    if (!world.Query<ArenaStoryExitBeaconComponent>().Any())
                    {
                        AddStoryExit(world, new Vector2(3050, 900));
                        StartEventDialogue(world, "FORTRESS CORE BREACHED! PERIMETER SHIELD OFFLINE—REACH THE EXTRACTION VECTOR!");
                        VectorAudioService.PlayExplosion(1.5f);
                    }
                }
            }
        }

        /// <summary>Returns false when the meltdown escape timer runs out (mission failed).</summary>
        private static bool UpdateWatcherEvents(World world, ref ArenaStoryComponent story, float deltaTime)
        {
            // Check Shield Pylons (NodeKind == 3)
            int livingPylons = 0;
            foreach (var nodeEntity in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>().ToList())
            {
                var comp = world.GetComponent<ArenaStoryDestructibleNodeComponent>(nodeEntity);
                if (comp.NodeKind == 3)
                {
                    var stats = world.GetComponent<StatsComponent>(nodeEntity);
                    if (!stats.IsDead && stats.Health > 0f) livingPylons++;
                }
            }

            bool bossAlive = false;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (!stats.IsDead && stats.Health > 0f)
                {
                    bossAlive = true;
                    stats.IsInvulnerable = livingPylons > 0;
                    world.AddComponent(boss, stats);

                    if (livingPylons == 0 && !story.FirstEventSent)
                    {
                        story.FirstEventSent = true;
                        if (world.TryGetComponent<BossPresentationComponent>(boss, out var presentation))
                        {
                            presentation.Name = "THE WATCHER // CORE EXPOSED";
                            world.AddComponent(boss, presentation);
                        }
                        StartEventDialogue(world, "SHIELD PYLONS DESTROYED! THE WATCHER'S CORE IS EXPOSED! FIRE AT WILL!");
                        VectorAudioService.PlayExplosion(1.2f);
                    }

                    if (!story.HalfEventSent && stats.HealthPercentage <= .5f)
                    {
                        story.HalfEventSent = true;
                        if (world.TryGetComponent<BossPresentationComponent>(boss, out var presentation))
                        {
                            presentation.Name = "THE WATCHER // PHASE 02: FRACTURE";
                            world.AddComponent(boss, presentation);
                        }
                        StartEventDialogue(world, "PHASE 02 // FRACTURE. WATCHER DASH WINDOWS ARE NOW SHORTER!");
                    }
                }
            }

            // When boss dies, initiate 35s meltdown escape sequence
            if (!bossAlive && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                story.FinaleCollapseRemaining = 35f;
                StartEventDialogue(world, "WATCHER DESTROYED! FACILITY MELTDOWN IMMINENT! 35 SECONDS TO EVACUATE!");
                VectorAudioService.PlayExplosion(2f);
                SpawnCollapse(world, new Vector2(1200, 900));
                AddStoryExit(world, new Vector2(1200, 240));
            }

            if (story.FinaleCollapseStarted)
            {
                story.FinaleCollapseRemaining -= deltaTime;
                if (story.FinaleCollapseRemaining <= 0f && !PlayerReachedExit(world))
                    return false;
            }
            return true;
        }

        private static void SpawnWatcher(World world)
        {
            bool rescueRoute = storyRoute(world);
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
            world.AddComponent(boss, new BossPhaseComponent(0, 1.4f));
            world.AddComponent(boss, new BossPresentationComponent("THE WATCHER // PHASE 01: SHIELDED"));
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
            world.AddComponent(relay, new PositionComponent(1188, 788));
            world.AddComponent(relay, new ArenaStoryRelayComponent(100f));
            world.AddComponent(relay, new ArenaVisualComponent(new Vector2(24), new Color(117, 225, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(relay, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.7f));
        }

        private static void ConfigureMissionLoadout(World world, ArenaStoryComponent story)
        {
            ArenaMetaProgressionComponent meta = default;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                break;
            }

            // Gear picked in Arcade isn't printed in Story: fall back to the free printer items.
            var primary = ArenaMetaSystem.IsStoryUnlocked(story, meta.PrimaryWeapon) ? meta.PrimaryWeapon : ArenaMetaSystem.StoryPrinterWeapons[0];
            var secondary = ArenaMetaSystem.IsStoryUnlocked(story, meta.SecondaryWeapon) ? meta.SecondaryWeapon : ArenaMetaSystem.StoryPrinterWeapons[0];
            var ability = ArenaMetaSystem.IsStoryUnlocked(story, meta.Ability) ? meta.Ability : ArenaMetaSystem.StoryPrinterAbilities[0];
            var kit = new ArenaLoadoutComponent(primary, secondary, ability);
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = story.PrimaryFirmwareLevel;
                weapon.SpreadLevel = 0;
                weapon.ProjectileDamage = 2f + story.PrimaryFirmwareLevel * 0.4f;
                weapon.AbilityInterval = Math.Max(2.5f, 7.5f - story.AbilityFirmwareLevel * 1.1f);
                weapon.SecondaryInterval = 1.0f;
                weapon.FireCooldown = 0f; weapon.SecondaryCooldown = 0f; weapon.AbilityCooldown = 0f;
                world.AddComponent(player, weapon);
                world.AddComponent(player, kit);
                world.AddComponent(player, new LoadoutSlotsComponent(kit.Primary.ToString(), kit.Secondary.ToString(), kit.Ability.ToString()));

                if (world.TryGetComponent<TopDownMovementComponent>(player, out var movement))
                {
                    float speed = 155f + story.ShipHullLevel * 6f;
                    if (story.EquippedAttachment == 1) speed += 25f;
                    movement.MoveSpeed = speed;
                    world.AddComponent(player, movement);
                }

                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash))
                {
                    dash.CooldownDuration = story.EquippedAttachment == 2 ? 0.45f : 0.65f;
                    world.AddComponent(player, dash);
                }

                if (world.TryGetComponent<StatsComponent>(player, out var stats))
                {
                    float maxHp = 6f + story.ShipHullLevel * 2f; // 3 hearts (6 HP) base, +1 heart per hull upgrade
                    stats.MaxHealth = maxHp;
                    stats.Health = maxHp;
                    stats.IsDead = false;
                    stats.IsInvulnerable = false;
                    world.AddComponent(player, stats);
                }

                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience))
                {
                    experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 999999;
                    world.AddComponent(player, experience);
                }
            }
        }

        private static void BuildMissionArena(World world, ArenaStoryComponent story)
        {
            ArenaBoundaryHelper.RemoveBoundaries(world);

            Color wall = story.Mission switch
            {
                0 => new Color(91, 145, 185),   // Asteroid Ruins: Cyan / Slate
                1 => new Color(110, 140, 185),  // Trench Run: Steel Cobalt
                2 => new Color(80, 210, 225),   // Defense Compound: Teal / Cyan
                3 => story.RouteChoice ? new Color(90, 230, 170) : new Color(245, 120, 70), // Fork: Emerald (Rescue) / Amber (Assault)
                4 => new Color(215, 80, 130),   // Watcher Colosseum: Crimson Violet
                _ => new Color(91, 129, 157)
            };

            switch (story.Mission)
            {
                case 0: // Signal Wake: 1920x1080 Asteroid Ruins
                    // Outer walls
                    AddStoryWall(world, new Rectangle(0, 0, 1920, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 1056, 1920, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 0, 24, 1080), wall);
                    AddStoryWall(world, new Rectangle(1896, 0, 24, 1080), wall);

                    // Inner bulkhead dividing ruins into 3 operational bays
                    AddStoryWall(world, new Rectangle(580, 24, 48, 380), wall);
                    AddStoryWall(world, new Rectangle(580, 676, 48, 380), wall);

                    AddStoryWall(world, new Rectangle(1280, 24, 48, 380), wall);
                    AddStoryWall(world, new Rectangle(1280, 676, 48, 380), wall);

                    // Cover pillars in central chamber
                    AddStoryWall(world, new Rectangle(880, 280, 64, 64), wall);
                    AddStoryWall(world, new Rectangle(980, 736, 64, 64), wall);

                    // 3 Transmission Pylons
                    AddStoryPylon(world, new Vector2(300, 280), 0);
                    AddStoryPylon(world, new Vector2(930, 540), 1);
                    AddStoryPylon(world, new Vector2(1600, 800), 2);
                    break;

                case 1: // Debris Run: 3600x720 Star Fox Trench
                    // Outer trench boundaries
                    AddStoryWall(world, new Rectangle(0, 0, 3600, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 696, 3600, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 0, 24, 720), wall);
                    AddStoryWall(world, new Rectangle(3576, 0, 24, 720), wall);

                    // Zone 1: Slalom barriers (X: 450 - 1100)
                    AddStoryWall(world, new Rectangle(500, 24, 70, 340), wall);
                    AddStoryWall(world, new Rectangle(950, 356, 70, 340), wall);

                    // Zone 2: Blast Gate 1 and Generator Node (X: 1400 - 1550)
                    AddStoryWall(world, new Rectangle(1450, 24, 40, 160), wall);
                    AddStoryWall(world, new Rectangle(1450, 536, 40, 160), wall);
                    AddStoryBlastGate(world, new Rectangle(1450, 184, 40, 352), 1, new Color(255, 130, 90));
                    AddDestructibleNode(world, new Vector2(1380, 110), nodeKind: 0, index: 1, maxHealth: 45f, new Color(255, 110, 90));

                    // Zone 3: Laser barrier and floating hazards (X: 1950 - 2400)
                    AddStoryWall(world, new Rectangle(2050, 24, 48, 180), wall);
                    AddStoryWall(world, new Rectangle(2050, 516, 48, 180), wall);
                    AddHazardLaser(world, new Vector2(2074, 204), new Vector2(2074, 516), cycleDuration: 3.2f, sweepSpeed: 0f, damage: 20f);

                    AddStoryWall(world, new Rectangle(2400, 200, 54, 320), wall);

                    // Zone 4: Blast Gate 2 and Generator Node (X: 2850 - 3000)
                    AddStoryWall(world, new Rectangle(2900, 24, 40, 140), wall);
                    AddStoryWall(world, new Rectangle(2900, 556, 40, 140), wall);
                    AddStoryBlastGate(world, new Rectangle(2900, 164, 40, 392), 2, new Color(255, 130, 90));
                    AddDestructibleNode(world, new Vector2(2820, 620), nodeKind: 0, index: 2, maxHealth: 60f, new Color(255, 110, 90));

                    // Extraction Beacon at end of trench
                    AddStoryExit(world, new Vector2(3450, 360));
                    break;

                case 2: // Defense Compound: 2400x1600 Teal Compound
                    // Outer walls
                    AddStoryWall(world, new Rectangle(0, 0, 2400, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 1576, 2400, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 0, 24, 1600), wall);
                    AddStoryWall(world, new Rectangle(2376, 0, 24, 1600), wall);

                    // Central Relay Bunker corners protecting the relay at (1200, 800)
                    AddStoryWall(world, new Rectangle(1040, 640, 120, 32), wall);
                    AddStoryWall(world, new Rectangle(1040, 640, 32, 120), wall);

                    AddStoryWall(world, new Rectangle(1240, 640, 120, 32), wall);
                    AddStoryWall(world, new Rectangle(1328, 640, 32, 120), wall);

                    AddStoryWall(world, new Rectangle(1040, 928, 120, 32), wall);
                    AddStoryWall(world, new Rectangle(1040, 840, 32, 120), wall);

                    AddStoryWall(world, new Rectangle(1240, 928, 120, 32), wall);
                    AddStoryWall(world, new Rectangle(1328, 840, 32, 120), wall);

                    // Outer perimeter ramparts
                    AddStoryWall(world, new Rectangle(480, 480, 50, 640), wall);
                    AddStoryWall(world, new Rectangle(1870, 480, 50, 640), wall);

                    // 2 Hostile Carrier Pods
                    AddCarrierPod(world, new Vector2(580, 420), 0);
                    AddCarrierPod(world, new Vector2(1820, 1180), 1);
                    break;

                case 3: // The Fork / Nexus: 3200x1800
                    // Outer walls
                    AddStoryWall(world, new Rectangle(0, 0, 3200, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 1776, 3200, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 0, 24, 1800), wall);
                    AddStoryWall(world, new Rectangle(3176, 0, 24, 1800), wall);

                    if (story.RouteChoice)
                    {
                        // Route Beta (Rescue Route, Emerald): Outpost ruins with 3 survivor beacons
                        AddStoryWall(world, new Rectangle(700, 300, 50, 600), wall);
                        AddStoryWall(world, new Rectangle(1500, 900, 50, 600), wall);
                        AddStoryWall(world, new Rectangle(2300, 300, 50, 600), wall);

                        AddStoryPylon(world, new Vector2(950, 1250), 0);
                        AddStoryPylon(world, new Vector2(1750, 550), 1);
                        AddStoryPylon(world, new Vector2(2550, 1250), 2);
                    }
                    else
                    {
                        // Route Alpha (Assault Route, Amber): Fortified bastion with 3 Sub-Cores
                        AddStoryWall(world, new Rectangle(800, 200, 60, 650), wall);
                        AddStoryWall(world, new Rectangle(800, 950, 60, 650), wall);

                        AddStoryWall(world, new Rectangle(1600, 200, 60, 600), wall);
                        AddStoryWall(world, new Rectangle(1600, 1000, 60, 600), wall);

                        AddStoryWall(world, new Rectangle(2300, 400, 60, 1000), wall);

                        // Hazard lasers guarding passages
                        AddHazardLaser(world, new Vector2(830, 850), new Vector2(830, 950), cycleDuration: 2.8f, sweepSpeed: 0f, damage: 25f);
                        AddHazardLaser(world, new Vector2(1630, 800), new Vector2(1630, 1000), cycleDuration: 2.8f, sweepSpeed: 0f, damage: 25f);

                        // 3 Sub-Cores
                        AddDestructibleNode(world, new Vector2(1150, 500), nodeKind: 2, index: 0, maxHealth: 75f, new Color(255, 140, 60), size: 48f);
                        AddDestructibleNode(world, new Vector2(1850, 1300), nodeKind: 2, index: 1, maxHealth: 75f, new Color(255, 140, 60), size: 48f);
                        AddDestructibleNode(world, new Vector2(2550, 700), nodeKind: 2, index: 2, maxHealth: 90f, new Color(255, 140, 60), size: 48f);
                    }
                    break;

                case 4: // The Watcher Colosseum: 2400x2400 Crimson Violet
                    // Outer walls
                    AddStoryWall(world, new Rectangle(0, 0, 2400, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 2376, 2400, 24), wall);
                    AddStoryWall(world, new Rectangle(0, 0, 24, 2400), wall);
                    AddStoryWall(world, new Rectangle(2376, 0, 24, 2400), wall);

                    // Colosseum octagonal corner bulkheads
                    AddStoryWall(world, new Rectangle(24, 24, 450, 48), wall);
                    AddStoryWall(world, new Rectangle(24, 24, 48, 450), wall);

                    AddStoryWall(world, new Rectangle(1926, 24, 450, 48), wall);
                    AddStoryWall(world, new Rectangle(2328, 24, 48, 450), wall);

                    AddStoryWall(world, new Rectangle(24, 1926, 48, 450), wall);
                    AddStoryWall(world, new Rectangle(24, 2328, 450, 48), wall);

                    AddStoryWall(world, new Rectangle(2328, 1926, 48, 450), wall);
                    AddStoryWall(world, new Rectangle(1926, 2328, 450, 48), wall);

                    // Colosseum inner arena pillars
                    AddStoryWall(world, new Rectangle(680, 700, 90, 90), wall);
                    AddStoryWall(world, new Rectangle(1630, 700, 90, 90), wall);
                    AddStoryWall(world, new Rectangle(680, 1500, 90, 90), wall);
                    AddStoryWall(world, new Rectangle(1630, 1500, 90, 90), wall);

                    // 2 Watcher Shield Pylons
                    AddDestructibleNode(world, new Vector2(725, 1100), nodeKind: 3, index: 0, maxHealth: 85f, new Color(255, 90, 140), size: 44f);
                    AddDestructibleNode(world, new Vector2(1675, 1100), nodeKind: 3, index: 1, maxHealth: 85f, new Color(255, 90, 140), size: 44f);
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

        private static void AddStoryBlastGate(World world, Rectangle bounds, int gateId, Color color)
        {
            var gate = world.CreateEntity();
            world.AddComponent(gate, new ArenaStoryObstacleComponent());
            world.AddComponent(gate, new ArenaStoryBlastGateComponent(gateId));
            world.AddComponent(gate, new PositionComponent(bounds.X, bounds.Y));
            world.AddComponent(gate, new ColliderComponent(new Rectangle(0, 0, bounds.Width, bounds.Height), ColliderComponent.ColliderType.Static));
            world.AddComponent(gate, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), color, Color.Black, 3f, ArenaGlyphType.Square));
            world.AddComponent(gate, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .15f, pulseFrequency: 2f));
        }

        private static void AddDestructibleNode(World world, Vector2 position, int nodeKind, int index, float maxHealth, Color color, float size = 36f, ArenaGlyphType glyph = ArenaGlyphType.Octagon)
        {
            var node = world.CreateEntity();
            world.AddComponent(node, new ArenaStoryObstacleComponent());
            world.AddComponent(node, new ArenaStoryDestructibleNodeComponent(nodeKind, index));
            world.AddComponent(node, new PositionComponent(position.X - size / 2, position.Y - size / 2));
            world.AddComponent(node, new ColliderComponent(new Rectangle(0, 0, (int)size, (int)size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(node, new StatsComponent(maxHealth, 1f, 0f, 1f));
            world.AddComponent(node, new EnemyComponent());
            world.AddComponent(node, new FactionComponent(Faction.Enemy));
            world.AddComponent(node, new DamageFlashOnHitComponent(Color.White, 0.12f));
            world.AddComponent(node, new DeathDespawnComponent(0.8f));
            world.AddComponent(node, new ArenaVisualComponent(new Vector2(size), color, Color.Black, 2.5f, glyph));
            world.AddComponent(node, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .18f, pulseFrequency: 2.2f));
        }

        private static void AddCarrierPod(World world, Vector2 position, int index)
        {
            var pod = world.CreateEntity();
            world.AddComponent(pod, new ArenaStoryObstacleComponent());
            world.AddComponent(pod, new ArenaStoryCarrierComponent(index, 3.5f));
            world.AddComponent(pod, new PositionComponent(position.X - 28, position.Y - 28));
            world.AddComponent(pod, new ColliderComponent(new Rectangle(0, 0, 56, 56), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pod, new StatsComponent(120f, 1f, 0f, 1f));
            world.AddComponent(pod, new EnemyComponent());
            world.AddComponent(pod, new FactionComponent(Faction.Enemy));
            world.AddComponent(pod, new DamageFlashOnHitComponent(Color.White, 0.12f));
            world.AddComponent(pod, new DeathDespawnComponent(1f));
            world.AddComponent(pod, new ArenaVisualComponent(new Vector2(56f), new Color(255, 90, 90), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(pod, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .18f, pulseFrequency: 2.2f));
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
            world.AddComponent(exit, new ArenaStoryExitBeaconComponent(65f));
            world.AddComponent(exit, new PositionComponent(center.X - 24f, center.Y - 24f));
            world.AddComponent(exit, new ArenaVisualComponent(new Vector2(48f), new Color(255, 215, 112), Color.Black, 3f, ArenaGlyphType.Diamond));
            world.AddComponent(exit, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .25f, pulseFrequency: 3.0f));
        }

        private static void AddHazardLaser(World world, Vector2 start, Vector2 end, float cycleDuration = 0f, float sweepSpeed = 0f, float damage = 15f)
        {
            var laser = world.CreateEntity();
            world.AddComponent(laser, new ArenaStoryObstacleComponent());
            world.AddComponent(laser, new HazardLaserComponent(start, end, cycleDuration, sweepSpeed, damage));
        }

        private static bool PlayerReachedExit(World world)
        {
            Vector2 playerCenter = FindPlayerCenter(world);
            foreach (var exit in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(exit);
                float radius = beacon.Radius > 0f ? beacon.Radius : 65f;
                Vector2 exitCenter = world.GetComponent<PositionComponent>(exit).Value + new Vector2(24f, 24f);
                if (Vector2.Distance(playerCenter, exitCenter) <= radius)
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
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) { experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 6; world.AddComponent(player, experience); }
            }
        }

        private static bool UpdateRelay(World world, float deltaTime, ref ArenaStoryComponent story)
        {
            bool alive = true;
            Vector2 relayPos = new Vector2(1200, 800);
            foreach (var relayEntity in world.Query<ArenaStoryRelayComponent, PositionComponent>().ToList())
            {
                var relay = world.GetComponent<ArenaStoryRelayComponent>(relayEntity);
                Vector2 center = world.GetComponent<PositionComponent>(relayEntity).Value + new Vector2(12);
                int nearby = 0;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
                    if (!world.GetComponent<StatsComponent>(enemy).IsDead && Vector2.DistanceSquared(center, world.GetComponent<PositionComponent>(enemy).Value) < 110f * 110f) nearby++;
                relay.Integrity -= nearby * deltaTime * 3.5f;
                bool repairing = false;
                foreach (var player in world.Query<PlayerComponent, PositionComponent>())
                {
                    if (Vector2.DistanceSquared(FindPlayerCenter(world), center) <= 75f * 75f)
                    {
                        relay.Integrity = Math.Min(100f, relay.Integrity + 15f * deltaTime);
                        repairing = true;
                    }
                }
                if (repairing)
                {
                    relay.PulseTimer -= deltaTime;
                    if (relay.PulseTimer <= 0f)
                    {
                        relay.PulseTimer = 0.75f;
                        VectorAudioService.PlayUplinkPulse();
                    }
                }
                if (!story.HalfEventSent && relay.Integrity <= 50f)
                {
                    story.HalfEventSent = true;
                    StartEventDialogue(world, "RELAY INTEGRITY COMPROMISED! STAND WITHIN DEFENSE RING TO RESTORE SIGNAL.");
                    VectorAudioService.PlayWarning();
                }
                if (relay.Integrity <= 0f) alive = false;
                world.AddComponent(relayEntity, relay);
            }

            // Update Carrier Pods
            int livingCarriers = 0;
            foreach (var carrierEntity in world.Query<ArenaStoryCarrierComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(carrierEntity);
                if (stats.IsDead || stats.Health <= 0f) continue;
                livingCarriers++;
                var carrier = world.GetComponent<ArenaStoryCarrierComponent>(carrierEntity);
                carrier.SpawnCooldown -= deltaTime;
                if (carrier.SpawnCooldown <= 0f)
                {
                    carrier.SpawnCooldown = 2.5f;
                    Vector2 podCenter = world.GetComponent<PositionComponent>(carrierEntity).Value + new Vector2(28f, 28f);
                    ArenaEnemyRole role = (carrier.Index == 0) ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser;
                    float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                    Vector2 spawnPos = podCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 42f;
                    var spawned = ArenaRunSystem.SpawnEnemyAt(world, role, spawnPos);
                    if (spawned != null) world.AddComponent(spawned, new ArenaStoryRelayTargetComponent());
                }
                world.AddComponent(carrierEntity, carrier);
            }

            if (!story.FirstEventSent && story.Elapsed > 0.6f)
            {
                story.FirstEventSent = true;
                StartEventDialogue(world, "HOSTILE CARRIER PODS DETECTED IN SECTORS ALPHA & BETA! DESTROY BOTH PODS!");
            }

            // Phase 3: When carriers are dead, start final 40s defense countdown
            if (livingCarriers == 0 && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                story.Remaining = 40f;
                StartEventDialogue(world, "CARRIERS DESTROYED! FINAL SIGNAL UPLINK ACTIVE—HOLD THE RELAY FOR 40 SECONDS!");
                VectorAudioService.PlayExplosion();
            }

            return alive;
        }

        /// <summary>Write the story-only upgrades (SP, firmware, printer unlocks) to vector_story.json.</summary>
        public static void PersistUpgrades(ArenaStoryComponent story)
        {
            var save = VectorSaveService.Story;
            if (save == null) return;
            save.HasStoryUpgrades = true;
            save.SkillPoints = story.SkillPoints;
            save.ShipHullLevel = story.ShipHullLevel;
            save.PrimaryFirmwareLevel = story.PrimaryFirmwareLevel;
            save.AbilityFirmwareLevel = story.AbilityFirmwareLevel;
            save.UnlockedWeaponsMask = story.UnlockedWeaponsMask;
            save.UnlockedAbilitiesMask = story.UnlockedAbilitiesMask;
            save.UnlockedAttachmentsMask = story.UnlockedAttachmentsMask;
            save.EquippedAttachment = story.EquippedAttachment;
            VectorSaveService.SaveStory();
        }

        private static void RestoreUpgrades(ref ArenaStoryComponent story)
        {
            var save = VectorSaveService.Story;
            story.SkillPoints = save.SkillPoints;
            story.ShipHullLevel = Math.Clamp(save.ShipHullLevel, 0, 3);
            story.PrimaryFirmwareLevel = Math.Clamp(save.PrimaryFirmwareLevel, 0, 3);
            story.AbilityFirmwareLevel = Math.Clamp(save.AbilityFirmwareLevel, 0, 3);
            story.UnlockedWeaponsMask = save.UnlockedWeaponsMask;
            story.UnlockedAbilitiesMask = save.UnlockedAbilitiesMask;
            story.UnlockedAttachmentsMask = save.UnlockedAttachmentsMask;
            story.EquippedAttachment = save.EquippedAttachment;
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
                2 => new[] { "RELAY CORE UNDER SIEGE! DESTROY THE 2 HOSTILE CARRIERS (ALPHA & BETA) DEPLOYING PERIMETER DRONES!", "STAND WITHIN THE CENTER CYAN RING TO RESTORE RELAY INTEGRITY IF DAMAGED." },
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

        private static string _currentDialogueLine = string.Empty;
        private static int _typewriterCharsRevealed = 0;
        private static float _typewriterTimer = 0f;

        private static void UpdateStoryText(World world, float deltaTime)
        {
            string line = string.Empty, speaker = string.Empty;
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
            {
                var d = world.GetComponent<CampaignDialogueSequenceComponent>(entity);
                if (d.Active && d.Lines != null && d.LineIndex < d.Lines.Length)
                {
                    speaker = d.Speaker;
                    line = d.Lines[d.LineIndex];
                    break;
                }
            }

            if (line != _currentDialogueLine)
            {
                _currentDialogueLine = line;
                _typewriterCharsRevealed = 0;
                _typewriterTimer = 0f;
            }

            string displayedText = string.Empty;
            if (!string.IsNullOrEmpty(_currentDialogueLine))
            {
                _typewriterTimer += deltaTime;
                while (_typewriterTimer >= 0.028f && _typewriterCharsRevealed < _currentDialogueLine.Length)
                {
                    _typewriterTimer -= 0.028f;
                    char nextChar = _currentDialogueLine[_typewriterCharsRevealed];
                    _typewriterCharsRevealed++;
                    VectorAudioService.PlayDialogueChirp(nextChar);
                }
                string partial = _currentDialogueLine.Substring(0, Math.Min(_typewriterCharsRevealed, _currentDialogueLine.Length));
                displayedText = string.IsNullOrEmpty(speaker) ? partial : $"{speaker}\n{partial}";
            }

            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryDialogueTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(textEntity);
                text.Text = displayedText;
                world.AddComponent(textEntity, text);
            }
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
                bool isStoryRunning = false;
                ArenaStoryComponent activeStory = default;
                foreach (var e in world.Query<ArenaStoryComponent>())
                {
                    var story = world.GetComponent<ArenaStoryComponent>(e);
                    if (!story.Active || story.AwaitingBriefing) continue;
                    isStoryRunning = true;
                    activeStory = story;
                    text.Text = $"OBJECTIVE // {Names[story.Mission]}";
                    if (world.TryGetComponent<CampaignObjectiveComponent>(e, out var objective))
                    {
                        string progress = objective.Type switch
                        {
                            CampaignObjectiveType.Eliminate => $"{Math.Min(objective.Current, objective.Required)}/{objective.Required}",
                            CampaignObjectiveType.Survive => $"SURVIVE {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.Defend => $"HOLD {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.ReachExit => GetExitDistanceText(world),
                            CampaignObjectiveType.Boss => objective.Current > 0 ? "LOCK BROKEN" : "ENGAGE",
                            _ => string.Empty
                        };
                        if (!string.IsNullOrEmpty(progress)) text.Text += $"  //  {progress}";
                    }
                }
                if (!isStoryRunning)
                {
                    text.Text = string.Empty;
                    world.AddComponent(textEntity, text);
                    continue;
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

                // Mission 1 Blast Gates
                int activeGates = 0;
                foreach (var g in world.Query<ArenaStoryBlastGateComponent>()) activeGates++;
                if (activeGates > 0)
                {
                    text.Text += $"  //  GATES: {activeGates} ACTIVE";
                }

                // Mission 2 Carriers & Relay
                int livingCarriers = 0;
                foreach (var c in world.Query<ArenaStoryCarrierComponent, StatsComponent>())
                    if (!world.GetComponent<StatsComponent>(c).IsDead && world.GetComponent<StatsComponent>(c).Health > 0f) livingCarriers++;
                if (activeStory.Mission == 2)
                {
                    float relayIntegrity = 100f;
                    foreach (var r in world.Query<ArenaStoryRelayComponent>())
                    {
                        relayIntegrity = world.GetComponent<ArenaStoryRelayComponent>(r).Integrity;
                        break;
                    }
                    if (!activeStory.FinaleCollapseStarted)
                    {
                        text.Text = $"OBJECTIVE // DESTROY HOSTILE CARRIERS: {2 - livingCarriers}/2  //  RELAY HEALTH: {relayIntegrity:0}%";
                    }
                    else
                    {
                        text.Text = $"OBJECTIVE // DEFEND RELAY: {MathF.Ceiling(activeStory.Remaining):0}s  //  RELAY HEALTH: {relayIntegrity:0}%";
                    }
                }

                // Mission 3 Fortress Sub-Cores
                int livingCores = 0;
                foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
                {
                    if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind == 2 && !world.GetComponent<StatsComponent>(n).IsDead && world.GetComponent<StatsComponent>(n).Health > 0f)
                        livingCores++;
                }
                if (livingCores > 0)
                {
                    text.Text += $"  //  SUB-CORES: {livingCores}";
                }

                // Mission 4 Shield Pylons
                int livingShields = 0;
                foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
                {
                    if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind == 3 && !world.GetComponent<StatsComponent>(n).IsDead && world.GetComponent<StatsComponent>(n).Health > 0f)
                        livingShields++;
                }
                if (livingShields > 0)
                {
                    text.Text += $"  //  SHIELDS: {livingShields}";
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
        private static string GetExitDistanceText(World world)
        {
            Vector2 playerPos = FindPlayerCenter(world);
            foreach (var e in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(e);
                float radius = beacon.Radius > 0f ? beacon.Radius : 65f;
                var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(24f, 24f);
                float dist = MathF.Max(0f, Vector2.Distance(playerPos, pos) - radius);
                return $"DISTANCE {dist:0}m";
            }
            return "ESCAPE SECTOR";
        }
        private static bool storyRoute(World world) { foreach (var e in world.Query<ArenaStoryComponent>()) return world.GetComponent<ArenaStoryComponent>(e).RouteChoice; return false; }
    }
}
