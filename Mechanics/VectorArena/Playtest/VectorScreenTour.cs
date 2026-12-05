using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Opens a menu screen directly, for footage of screens a bot cannot reach by playing (bot "screen-&lt;key&gt;", and the
    /// "screens" / "screens-play" tours). Story screens get plausible sandboxed progress (two missions cleared, some SP,
    /// some printer unlocks) so locked and unlocked states both show. Never used by the game itself.
    /// </summary>
    public static class VectorScreenTour
    {
        /// <summary>Front-end screens, in tour order.</summary>
        public static readonly string[] FrontEnd =
        {
            "codex", "codex-enemies", "codex-bosses", "codex-weapons", "codex-abilities", "codex-upgrades", "codex-modules", "codex-story",
            "printer", "printer-abilities", "printer-attachments", "firmware", "debrief", "failed",
        };

        /// <summary>Screens that need a run in progress (opened from gameplay).</summary>
        public static readonly string[] InPlay = { "pause", "levelup", "gameover", "sandbox", "sandbox-upgrades", "sandbox-hub", "sandbox-spawn", "sandbox-player", "sandbox-arena" };

        /// <summary>The sandbox menu page each sandbox key opens.</summary>
        public static int SandboxPage(string key) => key switch
        {
            "sandbox" => ArenaDebugSystem.SpawnGridPage,
            "sandbox-upgrades" => ArenaDebugSystem.UpgradesPage,
            "sandbox-spawn" => ArenaDebugSystem.SpawnPage,
            "sandbox-player" => ArenaDebugSystem.PlayerPage,
            "sandbox-arena" => ArenaDebugSystem.ArenaPage,
            _ => ArenaDebugSystem.HubPage,
        };

        public static bool IsFrontEnd(string key) => Array.IndexOf(FrontEnd, key) >= 0;
        public static bool IsInPlay(string key) => Array.IndexOf(InPlay, key) >= 0;

        /// <summary>The ArenaMetaProgressionComponent.FrontEndScreen a front-end key opens (-1 for in-play keys).</summary>
        public static int FrontEndScreen(string key) => key switch
        {
            "codex" => ArenaMetaSystem.CodexHubScreen,
            _ when key.StartsWith("codex-") => ArenaMetaSystem.CodexPageScreen,
            "printer" or "printer-abilities" or "printer-attachments" => 16,
            "firmware" => 15,
            "debrief" => 14,
            "failed" => 13,
            _ => -1,
        };

        /// <summary>Opens <paramref name="key"/>. Front-end keys work from anywhere; in-play keys need a live run. False if unknown.</summary>
        public static bool Open(World world, string key)
        {
            if (IsFrontEnd(key)) { OpenFrontEnd(world, key); return true; }
            switch (key)
            {
                case "pause": ArenaPauseSystem.SetPaused(world, true); return true;
                case "levelup":
                    foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>().ToList())
                    {
                        var experience = world.GetComponent<ArenaExperienceComponent>(player);
                        for (int i = Math.Max(1, experience.Required - experience.Current); i > 0; i--) ArenaPickupSystem.AddExperience(world, player);
                    }
                    return true;
                case "gameover":
                    // A real death: CombatSystem ends the run (reward, defeat record) the next frame.
                    foreach (var player in world.Query<PlayerComponent, StatsComponent>().ToList())
                    {
                        var stats = world.GetComponent<StatsComponent>(player);
                        stats.Health = 0f; stats.IsInvulnerable = false;
                        world.AddComponent(player, stats);
                    }
                    return true;
                case "sandbox":
                case "sandbox-upgrades":
                case "sandbox-hub":
                case "sandbox-spawn":
                case "sandbox-player":
                case "sandbox-arena":
                    foreach (var entity in world.Query<ArenaDebugSandboxComponent>().ToList())
                    {
                        var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(entity);
                        if (!sandbox.Active) ArenaSandboxTools.Begin(world, ref sandbox);
                        sandbox.Active = true; sandbox.MenuOpen = true; sandbox.Page = SandboxPage(key); sandbox.Selection = 0;
                        world.AddComponent(entity, sandbox);
                    }
                    SetHome(world, open: false);
                    return true;
            }
            return false;
        }

        private static void OpenFrontEnd(World world, string key)
        {
            int screen = FrontEndScreen(key);
            bool story = screen >= 13;
            if (story) PrepareStory(world, key);
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = true;
                if (story) ArenaMetaSystem.ShowStoryScreen(ref meta, screen);
                else
                {
                    meta.FrontEndScreen = 0; meta.MenuHistoryCount = 0;
                    ArenaMetaSystem.PushMenuScreen(ref meta, 7);
                    if (screen != 7) ArenaMetaSystem.PushMenuScreen(ref meta, screen);
                }
                meta.MenuSelection = 0;
                world.AddComponent(entity, meta);
            }
            if (screen == ArenaMetaSystem.CodexPageScreen) ArenaMetaSystem.CodexPage = CodexPageIndex(key.Substring(6));
            if (screen == 16) ArenaMetaSystem.PrinterTab = key == "printer-abilities" ? 1 : key == "printer-attachments" ? 2 : 0;
        }

        /// <summary>Index of the Codex page whose id is <paramref name="pageId"/> ("enemies", "bosses", ...), 0 if unknown.</summary>
        public static int CodexPageIndex(string pageId)
        {
            var pages = ECS_Base.Mechanics.VectorArena.Codex.VectorCodexContent.Pages;
            for (int i = 0; i < pages.Count; i++) if (pages[i].Category.Id == pageId) return i;
            return 0;
        }

        /// <summary>Story context for the story screens: in a story run, two missions cleared, SP to spend, a few prints.</summary>
        private static void PrepareStory(World world, string key)
        {
            if (!ArenaStorySystem.IsInStoryRun(world))
            {
                var save = StoryProgress.Save;
                var campaign = StoryProgress.Campaign;
                if (!StoryProgress.IsCompleted(save, campaign, 0))
                    StoryProgress.Complete(save, campaign, 0, 94f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact | StoryProgress.BonusPar);
                if (!StoryProgress.IsCompleted(save, campaign, 1))
                    StoryProgress.Complete(save, campaign, 1, 71f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact);
                ArenaStorySystem.OpenStory(world);
                ArenaStorySystem.SelectMission(world, Math.Min(2, Math.Max(0, campaign.Count - 1)));
            }
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.InRun = true;
                story.SkillPoints = Math.Max(story.SkillPoints, 5);
                story.ShipHullLevel = Math.Max(story.ShipHullLevel, 1);
                story.UnlockedWeaponsMask |= 0b11;    // single shot + spread
                story.UnlockedAbilitiesMask |= 0b1;
                story.UnlockedAttachmentsMask |= 0b1;
                if (key == "debrief")
                {
                    story.LastCompletedMission = Math.Max(0, story.Mission - 1);
                    story.LastMissionTime = 96.4f; story.LastMissionKills = 47;
                    story.LastMissionStartShips = 3; story.LastMissionShipsLeft = 2;
                    story.LastBonusMask = StoryProgress.BonusClear | StoryProgress.BonusPar; story.LastPaidBefore = StoryProgress.BonusClear;
                    story.LastMissionEarnedSP = 1; story.LastBestTime = 94f;
                }
                if (key == "failed") story.Failed = true;
                world.AddComponent(entity, story);
            }
        }

        private static void SetHome(World world, bool open)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = open;
                world.AddComponent(entity, meta);
            }
        }
    }
}
