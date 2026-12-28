using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.Checkpoints.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    public struct ArenaStoryComponent
    {
        public bool Active, AwaitingBriefing, InRun, Failed;
        /// <summary>Mission scripts' scratch flags (reset at every attempt).</summary>
        public bool FirstEventSent, HalfEventSent, FinaleCollapseStarted;
        /// <summary>Index into <see cref="StoryProgress.Campaign"/>.Missions.</summary>
        public int Mission;
        /// <summary>Route of this attempt (0 when the mission has none).</summary>
        public int Route;
        /// <summary>Counts mission launches in this world (retries included): the run log starts one log per attempt.</summary>
        public int Attempt;
        public int Spawned, KillsAtStart;
        /// <summary>Bit i = the mission's trigger i has already played this attempt.</summary>
        public int FiredTriggers;
        public float SpawnTimer, Remaining, Elapsed, FinaleCollapseRemaining, TitleCardRemaining;
        /// <summary>&gt; 0 while the post-mission radio plays (objective done, debrief screen next).</summary>
        public float DebriefRemaining;
        /// <summary>The mission was already cleared when this attempt started.</summary>
        public bool Replay;
        /// <summary>REWRITE was handed over during this attempt (M1; see <see cref="StoryRewrite"/>).</summary>
        public bool RewriteUnlocked;
        /// <summary>Rewrites completed this attempt (units and objects), and caged captives freed.</summary>
        public int Rewrites, CaptivesFreed;
        /// <summary>Ships unlocked this attempt (bit = ArenaShip): the radio says so once.</summary>
        public int ShipUnlocked;
        /// <summary>Mission scripts' extra scratch counter (reset at every attempt).</summary>
        public int Stage;
        /// <summary>Act III, this attempt: allies the Chorus wrote back, enemy channels you broke, rewrites refused (M11).</summary>
        public int TakenBack, ChannelsBroken, Rejections;

        // Story-exclusive upgrades & currency (saved in vector_story.json, never wiped by a replay).
        public int SkillPoints;
        public int ShipHullLevel;        // 0..3: +2 HP per level (base = 6 HP / 3 hearts)
        public int PrimaryFirmwareLevel; // 0..3: +damage, +fire rate
        public int AbilityFirmwareLevel; // 0..3: -cooldown, +power
        public int UnlockedWeaponsMask;  // Bitmask of printed weapons (ArenaMetaSystem.StoryPrinterWeapons order)
        public int UnlockedAbilitiesMask;// Bitmask of printed abilities
        public int UnlockedAttachmentsMask; // Bitmask of printed attachments (StoryAttachments order)
        public int EquippedAttachment;   // 0: none, else StoryAttachments index + 1

        // Debrief of the last completed attempt.
        public int LastCompletedMission;
        public float LastMissionTime;
        public int LastMissionKills;
        public int LastMissionShipsLeft;
        public int LastMissionStartShips;
        public int LastMissionEarnedSP;
        /// <summary>Bonuses this clear achieved / bonuses already paid before it.</summary>
        public int LastBonusMask, LastPaidBefore;
        public float LastBestTime;
        public bool LastWasFirstClear;
        /// <summary>Route map: the mission whose secret path this clear opened (-1 = none).</summary>
        public int LastRouteOpened;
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
    public struct ArenaStoryPylonComponent { public int Beat; public bool Lit; public ArenaStoryPylonComponent(int beat) { Beat = beat; Lit = false; } }

    /// <summary>Full-screen Story cards waiting to be shown (front-end screen 21), then where to go.</summary>
    public struct StoryCardsComponent
    {
        public StoryCard[] Cards;
        public int Index;
        public StoryNext Next;
        public int Mission;
        public StoryCard Current => Cards != null && Index >= 0 && Index < Cards.Length ? Cards[Index] : null;
    }

    /// <summary>
    /// Runs the Story: mission lifecycle (brief, launch, retry, respawn at checkpoints, complete, fail), radio, HUD text.
    /// What each mission is comes from <see cref="StoryProgress.Campaign"/> (Data/StoryMissions.cs); how it plays from
    /// its <see cref="StoryMissionScript"/>. Progress and upgrades go through <see cref="StoryProgress"/>.
    /// </summary>
    public class ArenaStorySystem
    {
        /// <summary>Front-end screens owned by the Story.</summary>
        public const int BriefingScreen = 11, FailedScreen = 13, DebriefScreen = 14, MissionSelectScreen = 20, CardScreen = 21;

        private static StoryCampaign Campaign => StoryProgress.Campaign;

        public void Update(World world, float deltaTime)
        {
            if (ArenaPauseSystem.IsPaused(world)) return;
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (story.DebriefRemaining > 0f)
                {
                    story.DebriefRemaining -= deltaTime;
                    if (story.DebriefRemaining <= 0f) { story.DebriefRemaining = 0f; world.AddComponent(entity, story); OpenDebrief(world); }
                    else world.AddComponent(entity, story);
                    continue;
                }
                if (story.InRun && !story.Failed && ArenaRunSystem.IsGameOver(world) && !TryRespawn(world))
                {
                    EndStoryAsFailed(world);
                    continue;
                }
                if (!story.Active || story.AwaitingBriefing || !Campaign.IsValidIndex(story.Mission)) continue;
                var mission = Campaign[story.Mission];
                story.Elapsed += deltaTime;
                story.TitleCardRemaining = Math.Max(0f, story.TitleCardRemaining - deltaTime);
                StoryRadio.UpdateAutoTriggers(world, ref story, mission);
                var result = mission.Script.Update(world, ref story, mission, deltaTime);
                // A failing mission must not write its stale copy back over the failure (see findings.md).
                if (result == StoryUpdate.Fail) { EndStoryAsFailed(world); continue; }
                StorySecrets.Update(world, ref story, mission, deltaTime); // route map: the hidden objective
                if (result == StoryUpdate.Complete)
                {
                    if (world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) { objective.Complete = true; world.AddComponent(entity, objective); }
                    CompleteMission(world, ref story);
                }
                world.AddComponent(entity, story);
            }
            UpdateStoryText(world, deltaTime);
        }

        public static bool IsActive(World world) => world.Query<ArenaStoryComponent>().Any(e => world.GetComponent<ArenaStoryComponent>(e).Active);
        public static bool IsInStoryRun(World world) => world.Query<ArenaStoryComponent>().Any(e => world.GetComponent<ArenaStoryComponent>(e).InRun);

        public static bool TryGetStory(World world, out Entity entity, out ArenaStoryComponent story)
        {
            foreach (var e in world.Query<ArenaStoryComponent>()) { entity = e; story = world.GetComponent<ArenaStoryComponent>(e); return true; }
            entity = null; story = default;
            return false;
        }

        public static StoryMission CurrentMission(World world) =>
            TryGetStory(world, out _, out var story) && Campaign.IsValidIndex(story.Mission) ? Campaign[story.Mission] : null;

        /// <summary>Enters Story from Home: loads the saved upgrades (a fresh kit only when none were ever saved) and puts
        /// the cursor on the furthest unlocked mission. Nothing is wiped, whatever was cleared before.</summary>
        public static void OpenStory(World world)
        {
            ClearStoryBattlefield(world);
            StoryRadio.Clear(world);
            var save = StoryProgress.Save;
            int resume = StoryProgress.ResumeIndex(save, Campaign);
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.InRun = true; story.Failed = false; story.DebriefRemaining = 0f;
                story.Spawned = 0; story.KillsAtStart = 0; story.SpawnTimer = 0f; story.Remaining = 0f;
                StoryProgress.ReadUpgrades(save, ref story);
                world.AddComponent(entity, story);
            }
            SelectMission(world, resume);
            ResetRunAndPlayer(world);
        }

        /// <summary>Kept for older callers: same as <see cref="OpenStory"/>.</summary>
        public static void OpenPilot(World world) => OpenStory(world);

        /// <summary>Points the Story at a mission (with its saved route). False if it is still locked.</summary>
        public static bool SelectMission(World world, int index)
        {
            var save = StoryProgress.Save;
            if (!StoryProgress.IsUnlocked(save, Campaign, index)) return false;
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Mission = index;
                story.Route = StoryProgress.GetRoute(save, Campaign, index);
                story.Replay = StoryProgress.IsCompleted(save, Campaign, index);
                story.AwaitingBriefing = true; story.Active = false; story.Failed = false;
                world.AddComponent(entity, story);
            }
            foreach (var campaignEntity in world.Query<CampaignRunComponent>().ToList())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.MissionIndex = index; campaign.BriefingOpen = true; campaign.Active = false;
                campaign.RouteChoiceOpen = Campaign[index].HasRoutes;
                world.AddComponent(campaignEntity, campaign);
            }
            return true;
        }

        /// <summary>Records the route picked on the briefing (saved at once, so resuming later uses it).</summary>
        public static void ChooseRoute(World world, int route)
        {
            if (!TryGetStory(world, out var entity, out var story) || !Campaign.IsValidIndex(story.Mission) || !Campaign[story.Mission].HasRoutes) return;
            var save = StoryProgress.Save;
            StoryProgress.SetRoute(save, Campaign, story.Mission, route);
            StoryProgress.Persist();
            story.Route = StoryProgress.GetRoute(save, Campaign, story.Mission);
            world.AddComponent(entity, story);
            foreach (var campaignEntity in world.Query<CampaignRunComponent>().ToList())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.RouteChoice = story.Route;
                world.AddComponent(campaignEntity, campaign);
            }
        }

        /// <summary>Retries the current mission in place (from its start, full lives).</summary>
        public static void RetryCurrentMission(World world)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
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

        /// <summary>Leaves the Story cleanly so a later Arcade run reapplies its own selected loadout.</summary>
        public static void ReturnToHome(World world)
        {
            ClearStoryBattlefield(world);
            StorySecrets.Clear(world);
            StoryRadio.Clear(world);
            foreach (var entity in world.Query<SectorCameraComponent>().ToList()) world.RemoveEntity(entity);
            RemovePlayerStoryState(world);
            foreach (var p in world.Query<PlayerComponent>().ToList())
            {
                if (world.TryGetComponent<ArenaExperienceComponent>(p, out var experience))
                {
                    experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 6;
                    world.AddComponent(p, experience);
                }
            }
            ArenaBoundaryHelper.CreateBoundaries(world, new Rectangle(0, 0, 960, 540));
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.InRun = false; story.Failed = false; story.DebriefRemaining = 0f;
                world.AddComponent(entity, story);
            }
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                run.IsGameOver = false;
                world.AddComponent(runEntity, run);
            }
            foreach (var cards in world.Query<StoryCardsComponent>().ToList()) world.RemoveComponent<StoryCardsComponent>(cards);
        }

        /// <summary>Abandons the running mission but stays in Story (back to the mission select). Progress is untouched.</summary>
        public static void LeaveMission(World world)
        {
            ClearStoryBattlefield(world);
            StorySecrets.Clear(world);
            StoryRadio.Clear(world);
            foreach (var entity in world.Query<SectorCameraComponent>().ToList()) world.RemoveEntity(entity);
            RemovePlayerStoryState(world);
            ArenaBoundaryHelper.CreateBoundaries(world, new Rectangle(0, 0, 960, 540));
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.Failed = false; story.DebriefRemaining = 0f;
                world.AddComponent(entity, story);
            }
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                run.IsGameOver = false;
                world.AddComponent(runEntity, run);
            }
            ResetRunAndPlayer(world, preserveKills: true);
        }

        /// <param name="routeChoice">Optional: choose a route first (same as <see cref="ChooseRoute"/>).</param>
        public static void BeginCurrentMission(World world, int routeChoice = -1)
        {
            if (routeChoice >= 0) ChooseRoute(world, routeChoice);
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!Campaign.IsValidIndex(story.Mission)) continue;
                var mission = Campaign[story.Mission];
                story.InRun = true;
                story.Attempt++;
                story.Active = true; story.AwaitingBriefing = false; story.Failed = false; story.DebriefRemaining = 0f;
                story.Spawned = 0; story.SpawnTimer = .7f; story.Elapsed = 0f; story.FiredTriggers = 0;
                story.FirstEventSent = false; story.HalfEventSent = false; story.FinaleCollapseStarted = false; story.FinaleCollapseRemaining = -1f;
                story.TitleCardRemaining = 2.6f; story.Remaining = 0f;
                story.RewriteUnlocked = false; story.Rewrites = 0; story.CaptivesFreed = 0; story.Stage = 0; story.ShipUnlocked = 0;
                story.TakenBack = 0; story.ChannelsBroken = 0; story.Rejections = 0;
                if (!mission.HasRoutes && string.IsNullOrEmpty(mission.RouteFrom)) story.Route = 0;
                story.Replay = StoryProgress.IsCompleted(StoryProgress.Save, Campaign, story.Mission);
                story.KillsAtStart = GetRun(world).Kills;
                foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
                {
                    var run = world.GetComponent<ArenaRunComponent>(runEntity);
                    run.IsGameOver = false;
                    world.AddComponent(runEntity, run);
                }
                StoryRadio.Clear(world);
                ClearMissionEnvironment(world);
                ConfigureMissionLoadout(world, story);
                ArenaBoundaryHelper.RemoveBoundaries(world);
                bool lens = StoryAttachments.IsEquipped(story, StoryAttachments.MagnetLens);
                mission.Script.Build(world, new StoryBuildContext
                {
                    Mission = mission, Route = story.Route, Accent = mission.AccentFor(story.Route),
                    ZoneRadiusScale = lens ? StoryAttachments.LensRadiusScale : 1f, ZoneChargeScale = lens ? StoryAttachments.LensChargeScale : 1f
                });
                int order = 0;
                foreach (var checkpoint in mission.CheckpointsFor(story.Route))
                {
                    var marker = world.CreateEntity();
                    world.AddComponent(marker, new ArenaStoryObstacleComponent());
                    world.AddComponent(marker, new CheckpointComponent(checkpoint.Area, checkpoint.Respawn, order++));
                }
                world.AddComponent(entity, mission.Script.CreateObjective(story.Route));

                Vector2 spawn = mission.SpawnFor(story.Route);
                foreach (var player in world.Query<PlayerComponent>().ToList())
                {
                    world.AddComponent(player, new StoryPlayerStateComponent(mission.Lives));
                    world.AddComponent(player, new RespawnPointComponent(spawn));
                    if (world.TryGetComponent<PositionComponent>(player, out var pos)) { pos.Value = spawn; world.AddComponent(player, pos); }
                    if (world.TryGetComponent<StatsComponent>(player, out var stats))
                    {
                        // MaxHealth comes from ConfigureMissionLoadout (6 HP + 2 per Hull firmware level).
                        stats.Health = stats.MaxHealth; stats.IsDead = false;
                        world.AddComponent(player, stats);
                    }
                }
                StorySecrets.Begin(world, mission);
                var sectorCamEntity = world.Query<SectorCameraComponent>().FirstOrDefault() ?? world.CreateEntity();
                world.AddComponent(sectorCamEntity, new SectorCameraComponent(CameraFramingMode.PlayerFollow, mission.Sector));
                mission.Script.Start(world, ref story, mission);
                StoryExpert.OnMissionBegin(world, mission, story.Mission); // round 2: medal tracking + EXPERT MODE remix
                foreach (var campaignEntity in world.Query<CampaignRunComponent>().ToList())
                {
                    var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                    campaign.Active = true; campaign.BriefingOpen = false; campaign.RouteChoiceOpen = false; campaign.MissionIndex = story.Mission; campaign.RouteChoice = story.Route;
                    world.AddComponent(campaignEntity, campaign);
                }
                StoryRadio.Say(world, mission.OpeningFor(story.Route));
                world.AddComponent(entity, story);
            }
        }

        /// <summary>CheckpointSystem callback: a short radio line and a chirp (only inside a running Story mission).</summary>
        public static void OnCheckpointReached(World world, Entity traveller, Entity checkpoint)
        {
            if (!world.HasComponent<PlayerComponent>(traveller) || !IsActive(world)) return;
            StoryRadio.Say(world, new[] { Campaign.CheckpointLine });
            VectorAudioService.PlayUplinkPulse();
        }

        /// <summary>Loses a ship and puts the player back at the last checkpoint. False when no ship is left.</summary>
        private static bool TryRespawn(World world)
        {
            foreach (var player in world.Query<PlayerComponent, StoryPlayerStateComponent>().ToList())
            {
                var state = world.GetComponent<StoryPlayerStateComponent>(player);
                if (state.Lives <= 1) return false;
                state.Lives--;
                world.AddComponent(player, state);
                if (world.TryGetComponent<StatsComponent>(player, out var stats))
                {
                    stats.Health = stats.MaxHealth; stats.IsDead = false;
                    world.AddComponent(player, stats);
                }
                CheckpointSystem.Respawn(world, player);
                InvulnerabilitySystem.Grant(world, player, 2.5f);
                foreach (var r in world.Query<ArenaRunComponent>().ToList())
                {
                    var run = world.GetComponent<ArenaRunComponent>(r);
                    run.IsGameOver = false;
                    world.AddComponent(r, run);
                }
                // Hostile shots already flying at the respawn point would be a cheap second death.
                foreach (var shot in world.Query<ArenaProjectileComponent>().ToList())
                    if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) world.RemoveEntity(shot);
                StoryRadio.Say(world, new[] { StoryLine.Nova(state.Lives == 1 ? "Ship lost. Last ship: back to the checkpoint." : $"Ship lost. {state.Lives} left: back to the checkpoint.") });
                VectorAudioService.PlayHit();
                return true;
            }
            return false;
        }

        private static void CompleteMission(World world, ref ArenaStoryComponent story)
        {
            var mission = Campaign[story.Mission];
            ClearHostiles(world);
            foreach (var shot in world.Query<ArenaProjectileComponent>().ToList()) world.RemoveEntity(shot);
            foreach (var relay in world.Query<ArenaStoryRelayComponent>().ToList()) world.RemoveEntity(relay);
            foreach (var laser in world.Query<HazardLaserComponent>().ToList()) world.RemoveEntity(laser);

            int shipsLeft = mission.Lives;
            foreach (var p in world.Query<StoryPlayerStateComponent>()) { shipsLeft = world.GetComponent<StoryPlayerStateComponent>(p).Lives; break; }
            foreach (var p in world.Query<PlayerComponent>().ToList()) InvulnerabilitySystem.Grant(world, p, 30f);

            var save = StoryProgress.Save;
            var record = StoryProgress.Record(save, Campaign, story.Mission);
            bool firstClear = !record.Completed;
            int paidBefore = record.BonusMask;
            int bonuses = StoryProgress.BonusesFor(shipsLeft, mission.Lives, story.Elapsed, mission.ParSeconds);
            // Route map: a met hidden objective opens its path before the clear picks the next mission.
            var (routeLines, routeOpened) = StorySecrets.Complete(world, story, mission, save, Campaign);
            story.LastRouteOpened = routeOpened;
            int earnedSP = StoryProgress.Complete(save, Campaign, story.Mission, story.Elapsed, bonuses);
            if (ArenaShipProgress.NoteCampaign(save)) Console.WriteLine("[ship] Prism unlocked: the campaign is complete");
            CurrencyWallet.Earn(ref story.SkillPoints, earnedSP);
            StoryProgress.WriteUpgrades(save, story);
            StoryProgress.Persist();

            story.LastCompletedMission = story.Mission;
            story.LastMissionTime = story.Elapsed;
            story.LastMissionKills = GetRun(world).Kills - story.KillsAtStart;
            story.LastMissionShipsLeft = shipsLeft;
            story.LastMissionStartShips = mission.Lives;
            story.LastMissionEarnedSP = earnedSP;
            story.LastBonusMask = bonuses;
            story.LastPaidBefore = paidBefore;
            story.LastBestTime = record.BestTime;
            story.LastWasFirstClear = firstClear;

            // Story clears also feed a little Arcade Core (only what was newly earned, so no farming there either).
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                if (earnedSP > 0) { CurrencyWallet.Earn(ref meta.Currency, earnedSP * 10); ArenaMetaSystem.SaveProgress(meta); }
                world.AddComponent(metaEntity, meta);
            }

            // Post-mission radio plays in the cleared arena, then the debrief screen opens.
            var debrief = routeLines.Concat(mission.DebriefFor(story.Route)).ToArray();
            StoryRadio.Clear(world);
            StoryRadio.Say(world, debrief);
            story.DebriefRemaining = Math.Max(1.2f, debrief.Sum(l => l.Duration) + .4f);
            story.TitleCardRemaining = 0f;
            if (!VectorAudioService.PlayJingle(JingleKind.MissionComplete)) VectorAudioService.PlayUpgrade(); // round 1: the mission fanfare
        }

        /// <summary>Footage only (bot "storyflow"): the running mission is cleared now, as if its objective had been met.</summary>
        internal static void CompleteForFootage(World world)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!story.Active || story.AwaitingBriefing || story.DebriefRemaining > 0f || !Campaign.IsValidIndex(story.Mission)) continue;
                CompleteMission(world, ref story);
                world.AddComponent(entity, story);
            }
        }

        /// <summary>Ends the post-mission radio and shows the debrief screen.</summary>
        private static void OpenDebrief(World world)
        {
            StoryRadio.Clear(world);
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = false; story.AwaitingBriefing = true; story.Failed = false;
                world.AddComponent(entity, story);
            }
            ClearStoryBattlefield(world);
            foreach (var camEntity in world.Query<SectorCameraComponent>().ToList()) world.RemoveEntity(camEntity);
            RemovePlayerStoryState(world);
            ArenaBoundaryHelper.CreateBoundaries(world, new Rectangle(0, 0, 960, 540));
            foreach (var campaignEntity in world.Query<CampaignRunComponent>().ToList())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.Active = false; campaign.BriefingOpen = true;
                world.AddComponent(campaignEntity, campaign);
            }
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true;
                ArenaMetaSystem.ShowStoryScreen(ref meta, DebriefScreen);
                world.AddComponent(metaEntity, meta);
            }
        }

        /// <summary>After the debrief: queue act / ending cards and decide where the front end goes next.</summary>
        public static StoryFlow FlowAfterDebrief(World world)
        {
            TryGetStory(world, out _, out var story);
            var flow = StoryProgress.AfterDebrief(Campaign, story.LastCompletedMission, story.LastWasFirstClear);
            if (flow.Next == StoryNext.Briefing) SelectMission(world, flow.Mission);
            else SelectMission(world, StoryProgress.ResumeIndex(StoryProgress.Save, Campaign));
            return flow;
        }

        /// <summary>Stores cards for screen 21.</summary>
        public static void QueueCards(World world, StoryFlow flow)
        {
            if (!TryGetStory(world, out var entity, out _)) return;
            world.AddComponent(entity, new StoryCardsComponent { Cards = flow.Cards.ToArray(), Index = 0, Next = flow.Next, Mission = flow.Mission });
        }

        public static bool TryGetCards(World world, out StoryCardsComponent cards)
        {
            foreach (var e in world.Query<StoryCardsComponent>()) { cards = world.GetComponent<StoryCardsComponent>(e); return cards.Current != null; }
            cards = default;
            return false;
        }

        /// <summary>Moves to the next card. False when the run of cards is over (the caller then goes to cards.Next).</summary>
        public static bool AdvanceCard(World world, out StoryCardsComponent cards)
        {
            foreach (var e in world.Query<StoryCardsComponent>().ToList())
            {
                cards = world.GetComponent<StoryCardsComponent>(e);
                cards.Index++;
                world.AddComponent(e, cards);
                return cards.Current != null;
            }
            cards = default;
            return false;
        }

        /// <summary>Write the story-only upgrades (SP, firmware, printer unlocks) to the story save.</summary>
        public static void PersistUpgrades(ArenaStoryComponent story)
        {
            var save = StoryProgress.Save;
            if (save == null) return;
            StoryProgress.WriteUpgrades(save, story);
            StoryProgress.Persist();
        }

        private static void ConfigureMissionLoadout(World world, ArenaStoryComponent story)
        {
            ArenaMetaProgressionComponent meta = default;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity); break; }

            // Gear picked in Arcade that isn't printed in Story gets a printed stand-in; the Story loadout shows the same kit.
            var kit = ArenaMetaSystem.StoryEffectiveLoadout(story, meta);
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>().ToList())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = story.PrimaryFirmwareLevel;
                weapon.SpreadLevel = 0;
                weapon.ProjectileDamage = ArenaWeaponSystem.BaseProjectileDamage + story.PrimaryFirmwareLevel * StoryFirmware.DamagePerRank;
                weapon.AbilityInterval = StoryFirmware.AbilityIntervalAt(story.AbilityFirmwareLevel);
                weapon.SecondaryInterval = 1.0f;
                weapon.FireCooldown = 0f; weapon.SecondaryCooldown = 0f; weapon.AbilityCooldown = 0f;
                world.AddComponent(player, weapon);
                world.AddComponent(player, kit);
                world.AddComponent(player, new LoadoutSlotsComponent(kit.Primary.ToString(), kit.Secondary.ToString(), kit.Ability.ToString()));

                if (world.TryGetComponent<TopDownMovementComponent>(player, out var movement))
                {
                    movement.MoveSpeed = 155f + story.ShipHullLevel * StoryFirmware.ThrustPerRank + (StoryAttachments.IsEquipped(story, StoryAttachments.KineticThruster) ? StoryAttachments.ThrusterSpeed : 0f);
                    world.AddComponent(player, movement);
                }
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash))
                {
                    dash.CooldownDuration = StoryAttachments.IsEquipped(story, StoryAttachments.ShieldBuffer) ? .45f : .65f;
                    world.AddComponent(player, dash);
                }
                ArenaMetaPerks.Clear(world, player); // Arcade meta modules never reach Story (firmware only)
                if (StoryAttachments.IsEquipped(story, StoryAttachments.ReflectiveCoil))
                    world.AddComponent(player, new ProjectileReflectorComponent(StoryAttachments.CoilRadius, StoryAttachments.CoilChance));
                else if (world.HasComponent<ProjectileReflectorComponent>(player))
                    world.RemoveComponent<ProjectileReflectorComponent>(player);

                var stats = world.GetComponent<StatsComponent>(player);
                float maxHp = StoryFirmware.HullAt(story.ShipHullLevel); // 3 hearts (6 HP) base, +1 heart per hull upgrade
                stats.MaxHealth = maxHp; stats.Health = maxHp; stats.IsDead = false; stats.IsInvulnerable = false;
                world.AddComponent(player, stats);
                ArenaShips.Apply(world, player, ArenaShipProgress.Selected); // the ship's rule (and its hull change) on top

                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience))
                {
                    experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 999999;
                    world.AddComponent(player, experience);
                }
            }
        }

        private static void RemovePlayerStoryState(World world)
        {
            foreach (var p in world.Query<StoryPlayerStateComponent>().ToList()) world.RemoveComponent<StoryPlayerStateComponent>(p);
            foreach (var p in world.Query<RespawnPointComponent>().ToList()) world.RemoveComponent<RespawnPointComponent>(p);
            foreach (var p in world.Query<ProjectileReflectorComponent>().ToList()) world.RemoveComponent<ProjectileReflectorComponent>(p);
        }

        private static void EndStoryAsFailed(World world)
        {
            StoryRadio.Clear(world);
            foreach (var storyEntity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(storyEntity);
                if (!story.InRun) continue;
                story.Active = false; story.AwaitingBriefing = false; story.Failed = true;
                world.AddComponent(storyEntity, story);
            }
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); run.IsGameOver = true; world.AddComponent(runEntity, run); }
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true;
                ArenaMetaSystem.ShowStoryScreen(ref meta, FailedScreen);
                world.AddComponent(metaEntity, meta);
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
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                world.AddComponent(runEntity, new ArenaRunComponent { Kills = preserveKills ? run.Kills : 0 });
            }
            foreach (var player in world.Query<PlayerComponent, PositionComponent, VelocityComponent, StatsComponent>().ToList())
            {
                var position = world.GetComponent<PositionComponent>(player); position.Value = new Vector2(472, 262); world.AddComponent(player, position);
                var velocity = world.GetComponent<VelocityComponent>(player); velocity.Value = Vector2.Zero; world.AddComponent(player, velocity);
                var stats = world.GetComponent<StatsComponent>(player); stats.Health = stats.MaxHealth; stats.IsDead = false; stats.IsInvulnerable = false; world.AddComponent(player, stats);
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) { experience.Choosing = false; experience.Current = 0; experience.Level = 0; experience.Required = 6; world.AddComponent(player, experience); }
            }
        }

        // ---------------- HUD text ----------------

        private static string _currentDialogueLine = string.Empty;
        private static int _typewriterCharsRevealed;
        private static float _typewriterTimer;

        /// <summary>Colour of the voice on the radio now (the overlay tints its frame with it).</summary>
        public static Color CurrentSpeakerColor { get; private set; } = StorySpeaker.Nova.Color;

        private static void UpdateStoryText(World world, float deltaTime)
        {
            bool onAir = StoryRadio.TryGetCurrent(world, out string speaker, out string role, out Color speakerColor, out string line);
            line ??= string.Empty;
            CurrentSpeakerColor = speakerColor;
            if (line != _currentDialogueLine)
            {
                _currentDialogueLine = line;
                _typewriterCharsRevealed = 0;
                _typewriterTimer = 0f;
            }

            if (!string.IsNullOrEmpty(_currentDialogueLine))
            {
                _typewriterTimer += deltaTime;
                while (_typewriterTimer >= 0.028f && _typewriterCharsRevealed < _currentDialogueLine.Length)
                {
                    _typewriterTimer -= 0.028f;
                    VectorAudioService.PlayDialogueChirp(_currentDialogueLine[_typewriterCharsRevealed]);
                    _typewriterCharsRevealed++;
                }
            }

            // Radio box (its own space above the loadout cards; the shared drawer wraps the whole line and reveals it).
            bool radioShown = onAir && !string.IsNullOrEmpty(_currentDialogueLine) && IsActive(world);
            var currentMission = CurrentMission(world);
            foreach (var boxEntity in world.Query<UIDialogueBoxComponent, ArenaStoryDialogueTextComponent>().ToList())
            {
                var box = world.GetComponent<UIDialogueBoxComponent>(boxEntity);
                box.Visible = radioShown;
                box.Speaker = speaker ?? string.Empty;
                box.SpeakerRole = role ?? string.Empty;
                box.Text = _currentDialogueLine;
                box.Revealed = _typewriterCharsRevealed;
                box.Accent = speakerColor;
                box.ShowRightPortrait = currentMission?.Boss != null;
                box.RightPortraitColor = new Color(220, 72, 92);
                world.AddComponent(boxEntity, box);
            }

            TryGetStory(world, out _, out var current);
            bool running = current.Active && !current.AwaitingBriefing && current.DebriefRemaining <= 0f && Campaign.IsValidIndex(current.Mission);
            var mission = running ? Campaign[current.Mission] : null;
            ArenaLoadoutComponent kit = default;
            bool hasKit = false;
            int lives = 0;
            foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>()) { kit = world.GetComponent<ArenaLoadoutComponent>(player); hasKit = true; break; }
            foreach (var playerEntity in world.Query<StoryPlayerStateComponent>()) { lives = Math.Max(0, world.GetComponent<StoryPlayerStateComponent>(playerEntity).Lives); break; }

            // Title card: MISSION 07 (kicker), COURIER (title), the objective, then the kit icons on their own row.
            foreach (var cardEntity in world.Query<UITitleCardComponent, ArenaStoryTitleTextComponent>().ToList())
            {
                var card = world.GetComponent<UITitleCardComponent>(cardEntity);
                card.Visible = running && current.TitleCardRemaining > 0f;
                if (card.Visible)
                {
                    card.Kicker = $"MISSION {Campaign.Code(current.Mission)}" + (StoryExpert.IsActive(world) ? "   EXPERT" : ""); // round 2
                    card.Title = mission.Name;
                    card.Subtitle = mission.ObjectiveFor(current.Route);
                    card.Alpha = MathHelper.Clamp(current.TitleCardRemaining / .4f, 0f, 1f);
                    card.Icons = hasKit ? new[] { ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaHudSystem.WeaponShape(kit.Primary), ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaHudSystem.WeaponShape(kit.Secondary), ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaHudSystem.AbilityShape(kit.Ability) } : Array.Empty<UIPreviewShape>();
                    card.IconColors = hasKit ? new[] { ArenaLoadouts.Weapon(kit.Primary).Color, ArenaLoadouts.Weapon(kit.Secondary).Color, ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaHudSystem.AbilityColor(kit.Ability) } : Array.Empty<Color>();
                }
                world.AddComponent(cardEntity, card);
            }

            // Objective panel: data from the mission script; drops below the boss header while a boss bar is up.
            bool bossUp = world.Query<ArenaBossComponent, StatsComponent>().Any(b => !world.GetComponent<StatsComponent>(b).IsDead);
            foreach (var panelEntity in world.Query<UIObjectivePanelComponent, ArenaStoryObjectiveTextComponent>().ToList())
            {
                var panel = world.GetComponent<UIObjectivePanelComponent>(panelEntity);
                panel.Visible = running;
                if (running)
                {
                    var objective = mission.Script.Objective(world, current);
                    StorySecrets.Decorate(world, mission, objective);
                    ApplyObjective(ref panel, objective, lives, mission.Lives);
                    if (StoryExpert.IsActive(world)) panel.Header = "EXPERT OBJECTIVE"; // round 2
                    panel.Bounds.Y = VectorHudLayout.ObjectivePanelY(ArenaWorld.PlayerMaxHealth(world), bossUp);
                }
                world.AddComponent(panelEntity, panel);
            }
        }

        /// <summary>Copies a script's objective into the shared panel (title, up to three lines, lives).</summary>
        internal static void ApplyObjective(ref UIObjectivePanelComponent panel, MissionObjective objective, int lives, int maxLives)
        {
            panel.Header = "OBJECTIVE";
            panel.Title = objective?.Title ?? string.Empty;
            var items = objective?.Items ?? new List<MissionObjectiveItem>();
            panel.Items = items.Take(UIObjectivePanelComponent.MaxItems)
                .Select(i => new UIObjectiveItem(i.Label, i.Value, i.Fraction, i.Color ?? MissionObjective.Calm, i.Done, i.Tint)).ToArray();
            panel.Lives = lives;
            panel.MaxLives = Math.Max(lives, maxLives);
        }

        /// <summary>Removes enemies and REWRITE allies (allies never carry over into another attempt or mission).</summary>
        private static void ClearHostiles(World world)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent>().ToList()) if (!world.HasComponent<PlayerComponent>(entity)) world.RemoveEntity(entity);
            foreach (var entity in world.Query<ArenaRewrittenComponent>().ToList()) world.RemoveEntity(entity);
        }
        private static ArenaRunComponent GetRun(World world) { foreach (var e in world.Query<ArenaRunComponent>()) return world.GetComponent<ArenaRunComponent>(e); return default; }
    }
}
