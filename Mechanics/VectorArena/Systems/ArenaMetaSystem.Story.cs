using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Story front-end flow: mission select (20), briefing (11), loadout (1), debrief (14), cards (21), failure (13).
    /// The menu stack is always rebuilt as HOME > ROUTE MAP > screen (round 2; the plain list is screen 20 on top of the map), so BACK leads somewhere sensible and the stack never grows.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Act shown on the mission select page.</summary>
        private static int _missionPageAct = 1;

        public static void ShowStoryScreen(ref ArenaMetaProgressionComponent meta, int screen)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Reset(ref stack, 0);
            // Round 2: the ROUTE MAP is the Story's front door (HOME > ROUTE MAP > screen); the plain list sits on top of it.
            UIScreenStack.Push(ref stack, RouteMapScreen);
            if (screen != RouteMapScreen) UIScreenStack.Push(ref stack, screen);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        private static void ResetMenuScreens(ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Reset(ref stack, 0);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        /// <summary>Act pages: every act in the data, plus the planned ones (shown as "in development").</summary>
        internal static int[] MissionPageActs()
        {
            var campaign = StoryProgress.Campaign;
            int last = Math.Max(campaign.PlannedActs, campaign.ActNumbers.DefaultIfEmpty(1).Max());
            return Enumerable.Range(1, Math.Max(1, last)).ToArray();
        }

        internal static int MissionPageAct => _missionPageAct;

        /// <summary>Rows on the current page (an act without missions shows one "in development" row).</summary>
        internal static int MissionSelectCount()
        {
            var campaign = StoryProgress.Campaign;
            return Math.Max(1, MissionSelectIndices(_missionPageAct).Length);
        }

        private static int NavigateMissionSelect(int selected, int count, UISelectionCommandComponent command) =>
            NavigateList(selected, count, new UISelectionCommandComponent { Up = command.Up, Down = command.Down });

        private static void ChangeMissionPage(ref ArenaMetaProgressionComponent meta, int direction)
        {
            var acts = MissionPageActs();
            int index = Array.IndexOf(acts, _missionPageAct);
            int next = Math.Clamp(index + direction, 0, acts.Length - 1);
            if (next == index) return;
            _missionPageAct = acts[next];
            meta.MenuSelection = 0;
            VectorAudioService.PlayUiSound(UiSound.Tab);
        }

        /// <summary>Story front door (round 2): the ROUTE MAP, cursor on the current / next mission.</summary>
        private static void GoToMissionSelect(World world, ref ArenaMetaProgressionComponent meta) => ShowRouteMap(world, ref meta);

        /// <summary>The plain mission list (screen 20), as before the route map.</summary>
        private static void GoToMissionList(World world, ref ArenaMetaProgressionComponent meta)
        {
            ShowStoryScreen(ref meta, ArenaStorySystem.MissionSelectScreen);
            var campaign = StoryProgress.Campaign;
            int index = ArenaStorySystem.TryGetStory(world, out _, out var story) && campaign.IsValidIndex(story.Mission)
                ? story.Mission : StoryProgress.ResumeIndex(StoryProgress.Save, campaign);
            if (!campaign.IsValidIndex(index)) { _missionPageAct = 1; return; }
            _missionPageAct = campaign[index].Act;
            meta.MenuSelection = Math.Max(0, Array.IndexOf(MissionSelectIndices(_missionPageAct), index));
        }

        private static void LaunchFromMissionSelect(World world, ref ArenaMetaProgressionComponent meta)
        {
            var campaign = StoryProgress.Campaign;
            var rows = MissionSelectIndices(_missionPageAct);
            int index = meta.MenuSelection >= 0 && meta.MenuSelection < rows.Length ? rows[meta.MenuSelection] : -1;
            if (!campaign.IsValidIndex(index) || campaign[index].Act != _missionPageAct || !ArenaStorySystem.SelectMission(world, index))
            {
                VectorAudioService.PlayUiSound(UiSound.Locked);
                return;
            }
            var flow = StoryProgress.BeforeBriefing(campaign, index);
            if (flow.Cards.Count > 0)
            {
                ArenaStorySystem.QueueCards(world, flow);
                ShowStoryScreen(ref meta, ArenaStorySystem.CardScreen);
            }
            else ShowBriefing(world, ref meta);
        }

        private static void ShowBriefing(World world, ref ArenaMetaProgressionComponent meta)
        {
            ShowStoryScreen(ref meta, 11);
            var mission = ArenaStorySystem.CurrentMission(world);
            if (mission != null && mission.HasRoutes && ArenaStorySystem.TryGetStory(world, out _, out var story))
                meta.MenuSelection = Math.Clamp(story.Route, 0, mission.Routes.Length - 1);
        }

        /// <summary>CONTINUE on the debrief or on a card.</summary>
        private static void StoryContinue(World world, ref ArenaMetaProgressionComponent meta)
        {
            if (meta.FrontEndScreen == ArenaStorySystem.CardScreen)
            {
                if (ArenaStorySystem.AdvanceCard(world, out var cards)) { meta.MenuSelection = 0; return; }
                GoTo(world, ref meta, cards.Next);
                return;
            }
            var flow = ArenaStorySystem.FlowAfterDebrief(world);
            if (flow.Cards.Count > 0)
            {
                ArenaStorySystem.QueueCards(world, flow);
                ShowStoryScreen(ref meta, ArenaStorySystem.CardScreen);
            }
            else GoTo(world, ref meta, flow.Next);
        }

        private static void GoTo(World world, ref ArenaMetaProgressionComponent meta, StoryNext next)
        {
            switch (next)
            {
                case StoryNext.Briefing: ShowBriefing(world, ref meta); break;
                case StoryNext.Home: ArenaStorySystem.ReturnToHome(world); ResetMenuScreens(ref meta); break;
                default: GoToMissionSelect(world, ref meta); break;
            }
        }

        private static int StoryChoiceCount(World world)
        {
            var mission = ArenaStorySystem.CurrentMission(world);
            return mission != null && mission.HasRoutes ? mission.Routes.Length : 1;
        }

        private static int PrinterCount() => _printerTab == 0 ? StoryPrinterWeapons.Length : _printerTab == 1 ? StoryPrinterAbilities.Length : StoryAttachments.Count;

        /// <summary>Section headings of the mission select rows (the act title above the first row).</summary>
        internal static string[] MissionSelectSections()
        {
            var sections = new string[MissionSelectCount()];
            var act = StoryProgress.Campaign.Act(_missionPageAct);
            sections[0] = act?.Title ?? $"ACT {StoryCampaign.Roman(_missionPageAct)}";
            return sections;
        }

        private static string FormatTime(float seconds) => seconds <= 0f ? "--:--" : $"{(int)(seconds / 60f):00}:{(int)(seconds % 60f):00}";

        /// <summary>Mission select page: act header, one row per mission (tick, best time, locked rows greyed).</summary>
        private static void FillMissionSelect(ref UISelectionMenuComponent menu, World world)
        {
            var campaign = StoryProgress.Campaign;
            var save = StoryProgress.Save;
            var indices = MissionSelectIndices(_missionPageAct);
            menu.UseMissionSelectLayout = true;
            menu.Title = "MISSION SELECT";
            var acts = MissionPageActs();
            int page = Array.IndexOf(acts, _missionPageAct);
            var act = campaign.Act(_missionPageAct);
            // Act page header: "ACT III" small, the act name big; arrows are drawn when there is a page that way.
            menu.Kicker = act?.Kicker ?? $"ACT {StoryCampaign.Roman(_missionPageAct)}";
            menu.SideTitle = act?.Title ?? string.Empty;
            menu.EntryIcons = Array.Empty<UIIconType>();
            menu.ScrollOffset = (page > 0 ? 1 : 0) | (page < acts.Length - 1 ? 2 : 0);
            ArenaStorySystem.TryGetStory(world, out _, out var story);
            menu.StatusText = $"{story.SkillPoints}";
            menu.SettingSections = MissionSelectSections();
            if (indices.Length == 0)
            {
                menu.Entries = new[] { "IN DEVELOPMENT" };
                menu.EntryKickers = new[] { "--" };
                menu.Details = new[] { $"Act {StoryCampaign.Roman(_missionPageAct)} is still being written." };
                menu.SettingValueLabels = new[] { "LOCKED" };
                menu.SettingDisabled = new[] { true };
                menu.EntryCurrentRanks = new[] { 0 };
                menu.EntryCosts = new[] { 0 };
                menu.EntryMaxRanks = new[] { 0 };
            }
            else
            {
                menu.Entries = indices.Select(i => campaign[i].Name).ToArray();
                menu.EntryKickers = indices.Select(i => campaign.Code(i)).ToArray();
                menu.SettingDisabled = indices.Select(i => !StoryProgress.IsUnlocked(save, campaign, i)).ToArray();
                menu.EntryCurrentRanks = indices.Select(i => StoryProgress.IsCompleted(save, campaign, i) ? 1 : 0).ToArray();
                // Best time on the right, SP bonuses as pips (EntryCosts earned of EntryMaxRanks).
                menu.SettingValueLabels = indices.Select(i =>
                {
                    if (!StoryProgress.IsUnlocked(save, campaign, i)) return "LOCKED";
                    var record = StoryProgress.Find(save, campaign[i].Id);
                    return record == null || !record.Completed ? "NEW" : FormatTime(record.BestTime);
                }).ToArray();
                menu.EntryCosts = indices.Select(i => StoryProgress.Find(save, campaign[i].Id) is { } record ? StoryProgress.CountBits(record.BonusMask) : 0).ToArray();
                menu.EntryMaxRanks = indices.Select(i => StoryProgress.IsUnlocked(save, campaign, i) ? StoryProgress.AllBonuses.Length : 0).ToArray();
                menu.Details = indices.Select(i => StoryProgress.IsUnlocked(save, campaign, i)
                    ? campaign[i].BriefingFor(StoryProgress.GetRoute(save, campaign, i))
                    : VectorDemo.AllowsAct(campaign[i].Act) ? "Clear the previous mission to unlock." : VectorDemo.LockedLine).ToArray();
            }
            int cleared = indices.Count(i => StoryProgress.IsCompleted(save, campaign, i));
            menu.Footnote = indices.Length > 0 ? $"{cleared} / {indices.Length} CLEARED" : string.Empty;
            menu.Hints = new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("ACT"), UIKeyHints.Confirm("BRIEFING"), UIKeyHints.Back("ROUTE MAP") };
        }
    }
}
