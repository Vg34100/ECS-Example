using System;
using System.Linq;
using Microsoft.Xna.Framework;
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
    /// Story medals in the menus (round 2): the debrief's score and medal strip (14), the MEDALS screen (28: pages STORY /
    /// EXPERT / REWARDS), mission select's medal line and EXPERT toggle, and ship colors on the SHIPS screen.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Screen ids: 27 is vr2-routes' route map, 28 is MEDALS (checked against findings.md, 2026-12-27).</summary>
        public const int MedalsScreen = 28;
        public const int MedalPageStory = 0, MedalPageExpert = 1, MedalPageRewards = 2, MedalPageCount = 3;

        private static int _medalPage;
        internal static int MedalPage { get => _medalPage; set => _medalPage = Math.Clamp(value, 0, MedalPageCount - 1); }

        internal static readonly Color MedalGold = new Color(255, 213, 111);
        internal static readonly UIPreviewShape[] MedalShapes = { UIPreviewShape.Star, UIPreviewShape.Diamond, UIPreviewShape.Ring };

        internal static Color MedalColor(bool expert) => expert ? StoryExpertTuning.Accent : MedalGold;

        // ---------------- debrief ----------------

        /// <summary>Screen 14: the Story score row and the medal strip (clears it when there is no settled clear).</summary>
        internal static void FillDebriefMedals(ref UISelectionMenuComponent menu, World world)
        {
            menu.ResultMedalLabels = Array.Empty<string>();
            menu.ResultScoreValue = null;
            if (!StoryMedalTracker.TryGet(world, out var run) || !run.Settled) return;
            var result = run.Result;
            var row = StoryMedals.RowFor(run.MissionId);
            int par = StoryMedals.ParScore(row, run.Expert);
            menu.ResultMedalAccent = MedalColor(run.Expert);
            menu.ResultScoreLabel = run.Expert ? "EXPERT SCORE" : "STORY SCORE";
            menu.ResultScoreValue = result.Score.ToString("N0");
            menu.ResultScoreNote = result.NewBest && result.BestBefore > 0 ? $"RECORD   PAR {par:N0}" : $"PAR {par:N0}";
            menu.ResultMedalLabels = StoryMedals.All.Select(StoryMedals.Name).ToArray();
            menu.ResultMedalShapes = MedalShapes;
            menu.ResultMedalStates = StoryMedals.All.Select(m => (result.New & m) != 0 ? 2 : ((result.Before | result.Earned) & m) != 0 ? 1 : 0).ToArray();
            menu.ResultMedalReveal = StoryMedals.All.Select((m, i) => (run.RevealClock - StoryMedalSystem.RevealTime(i)) / StoryMedalSystem.RevealStep).ToArray();
            menu.ResultMedalRules = StoryMedals.All.Select(m => ShortRule(m, row, run.Expert)).ToArray();
            var best = result.Before | result.Earned;
            menu.ResultMedalTitle = run.Expert ? "EXPERT MEDALS" : "MEDALS";
            string reward = result.Rewards != null && result.Rewards.Length > 0 ? StoryMedalRewards.Get(result.Rewards[^1])?.Title : null;
            menu.ResultMedalNote = reward != null ? $"UNLOCKED  {reward}" : $"BEST {StoryMedals.CountOf(best)} / {StoryMedals.PerMission}  TOTAL {StoryMedals.Total()}";
        }

        /// <summary>The medal rule, short enough for a debrief cell.</summary>
        internal static string ShortRule(StoryMedal medal, StoryMedalRow row, bool expert) => medal switch
        {
            StoryMedal.Score => $"{StoryMedals.ParScore(row, expert):N0} or more",
            StoryMedal.Clean => "1 hit at most",
            StoryMedal.Keep => row.Keep == StoryKeepRule.NoShipLost ? "No ship lost" : "No ally lost",
            _ => "",
        };

        // ---------------- MEDALS screen ----------------

        internal static int MedalRowCount() => _medalPage == MedalPageRewards ? StoryMedalRewards.Track.Length : Math.Max(1, StoryProgress.Campaign.Count);

        /// <summary>Screen 28: one row per mission (Story or Expert page) or per reward.</summary>
        internal static void FillMedalsMenu(ref UISelectionMenuComponent menu)
        {
            var campaign = StoryProgress.Campaign;
            int total = StoryMedals.Total();
            menu.Title = "MEDALS";
            menu.UseUpgradeTableLayout = true;
            string[] pages = { "STORY", "EXPERT", "REWARDS" };
            var next = StoryMedalRewards.Next();
            string nextLine = next == null ? "EVERY REWARD EARNED" : $"NEXT  {next.Title} AT {next.Medals}";
            menu.Kicker = $"{pages[_medalPage]}  ·  {total} MEDALS"; // the next reward goes in the footnote: a long kicker ran into the title
            menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Key("Q / E", "LB / RB", "PAGE"), UIKeyHints.Back() };
            if (_medalPage == MedalPageRewards) { FillRewardRows(ref menu, total); return; }
            bool expert = _medalPage == MedalPageExpert;
            var save = StoryProgress.Save;
            var missions = campaign.Missions;
            var infos = missions.Select(m => StoryMedals.For(m.Id)).ToArray();
            bool locked(int i) => expert ? !StoryExpert.IsUnlocked : !StoryProgress.IsUnlocked(save, campaign, i);
            menu.Entries = missions.Select((m, i) => locked(i) && !expert ? "???" : m.Name).ToArray();
            menu.EntryKickers = missions.Select((m, i) => $"ACT {StoryCampaign.Roman(m.Act)}  ·  {StoryCampaign.Number(i)}").ToArray();
            menu.Details = missions.Select((m, i) =>
            {
                if (locked(i)) return expert ? "EXPERT MODE unlocks on the reward track, after the ending." : "Not reached yet.";
                var info = infos[i];
                var have = expert ? info.BestExpert : info.Best;
                int best = expert ? info.BestExpertScore : info.BestScore;
                int par = expert ? info.ExpertParScore : info.ParScore;
                var earned = StoryMedals.All.Where(x => (have & x) != 0).Select(StoryMedals.Name).ToArray();
                string medals = earned.Length == 0 ? "No medals yet" : "Earned " + string.Join(", ", earned);
                string keep = info.Row.Keep == StoryKeepRule.NoShipLost ? "KEEP here: no ship lost" : "KEEP: no ally lost";
                return $"BEST {(best > 0 ? best.ToString("N0") : "none")}, PAR {par:N0}.  {medals}.  {keep}.";
            }).ToArray();
            var color = MedalColor(expert);
            menu.EntryPreviewShapes = missions.Select(_ => UIPreviewShape.Star).ToArray();
            menu.EntryPreviewColors = missions.Select((m, i) =>
            {
                int count = expert ? infos[i].ExpertCount : infos[i].Count;
                return locked(i) ? LockedTint : count >= 3 ? color : count > 0 ? Color.Lerp(color, LockedTint, .45f) : LockedTint;
            }).ToArray();
            menu.EntryBadges = missions.Select((m, i) => locked(i) ? "LOCKED" : (expert ? infos[i].ExpertCount : infos[i].Count) >= 3 ? "ALL 3" : "").ToArray();
            menu.EntryCurrentRanks = missions.Select((m, i) => locked(i) ? 0 : expert ? infos[i].ExpertCount : infos[i].Count).ToArray();
            menu.EntryMaxRanks = missions.Select(_ => StoryMedals.PerMission).ToArray();
            menu.Footnote = string.Join("  ·  ", campaign.ActNumbers.Select(a => $"ACT {StoryCampaign.Roman(a)}  {StoryMedals.TotalForAct(a, expert)} / {StoryMedals.Possible(a)}"))
                + (expert ? $"  ·  EXPERT {(StoryExpert.IsUnlocked ? (StoryExpert.Selected ? "ON" : "OFF") : "LOCKED")}" : "") + $"  ·  {nextLine}";
        }

        private static void FillRewardRows(ref UISelectionMenuComponent menu, int total)
        {
            var track = StoryMedalRewards.Track;
            var next = StoryMedalRewards.Next();
            menu.Entries = track.Select(r => r.Title).ToArray();
            menu.EntryKickers = track.Select(r => $"AT {r.Medals} MEDALS").ToArray();
            menu.Details = track.Select(r => r.Detail).ToArray();
            menu.EntryPreviewShapes = track.Select(r => r.Kind switch
            {
                StoryRewardKind.ShipColor => UIPreviewShape.RoundedSquare,
                StoryRewardKind.Ship => UIPreviewShape.None,
                StoryRewardKind.Expert => UIPreviewShape.Burst,
                _ => UIPreviewShape.Fork,
            }).ToArray();
            menu.EntryOutlines = track.Select(r => r.Kind == StoryRewardKind.Ship ? ArenaShips.Get(r.Ship).Outline : null).ToArray();
            menu.EntryPreviewColors = track.Select(r => StoryMedalRewards.IsEarned(r, total) ? StoryMedalRewards.ColorOf(r) : Color.Lerp(StoryMedalRewards.ColorOf(r), LockedTint, .6f)).ToArray();
            menu.EntryBadges = track.Select(r => StoryMedalRewards.IsEarned(r, total) ? "UNLOCKED" : r == next ? "NEXT" : "LOCKED").ToArray();
            // Progress toward each reward as five whole pips (ten ran past the row).
            menu.EntryCurrentRanks = track.Select(r => (int)Math.Floor(5f * Math.Min(total, r.Medals) / Math.Max(1, r.Medals))).ToArray();
            menu.EntryMaxRanks = track.Select(_ => 5).ToArray();
            int stillNeeded = next == null ? 0 : Math.Max(0, next.Medals - total);
            menu.Footnote = next == null ? $"{total} MEDALS. Every reward is yours."
                : stillNeeded > 0 ? $"{total} MEDALS. {stillNeeded} more for {next.Title}. Story and EXPERT medals both count."
                : $"{total} MEDALS. {next.Title} also needs the campaign finished.";
        }

        /// <summary>Screen 28 input: Q / E (LB / RB) or left / right flip the page.</summary>
        private static void UpdateMedalsScreen(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command)
        {
            int step = command.PageNext || command.Right ? 1 : command.PagePrevious || command.Left ? -1 : 0;
            if (step == 0) return;
            _medalPage = ((_medalPage + step) % MedalPageCount + MedalPageCount) % MedalPageCount;
            meta.MenuSelection = 0;
            VectorAudioService.PlayUiSound(UiSound.Tab);
        }

        /// <summary>Opens MEDALS (from mission select: E / RB).</summary>
        internal static void OpenMedals(ref ArenaMetaProgressionComponent meta, int page = MedalPageStory)
        {
            _medalPage = page;
            PushMenuScreen(ref meta, MedalsScreen);
            VectorAudioService.PlayUiSound(UiSound.Tab);
        }

        // ---------------- mission select ----------------

        /// <summary>
        /// Mission select extras: E / RB opens MEDALS, Q / LB toggles EXPERT MODE once it is unlocked. True when the frame's
        /// input was used here.
        /// </summary>
        private static bool UpdateMissionSelectMedals(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command)
        {
            if (command.PageNext) { OpenMedals(ref meta, StoryExpert.Selected ? MedalPageExpert : MedalPageStory); return true; }
            if (command.PagePrevious)
            {
                if (!StoryExpert.IsUnlocked) VectorAudioService.PlayUiSound(UiSound.Locked);
                else { StoryExpert.Toggle(); VectorAudioService.PlayUiSound(UiSound.Toggle); } // on and off both click
                return true;
            }
            return false;
        }

        /// <summary>Mission select: the medal line under the list, EXPERT in the kicker, and the extra hints.</summary>
        internal static void DecorateMissionSelect(ref UISelectionMenuComponent menu)
        {
            var campaign = StoryProgress.Campaign;
            int act = _missionPageAct;
            bool expert = StoryExpert.Selected;
            string medals = $"MEDALS {StoryMedals.TotalForAct(act, expert)} / {StoryMedals.Possible(act)}";
            menu.Footnote = string.IsNullOrEmpty(menu.Footnote) ? medals : $"{menu.Footnote}  ·  {medals}";
            if (expert) menu.Kicker = $"{menu.Kicker}  ·  EXPERT";
            // Each row's detail ends with its medals.
            var indices = Enumerable.Range(0, campaign.Count).Where(i => campaign[i].Act == act).ToArray();
            if (menu.Details != null && menu.Details.Length == indices.Length)
            {
                var save = StoryProgress.Save;
                for (int r = 0; r < indices.Length; r++)
                {
                    if (!StoryProgress.IsUnlocked(save, campaign, indices[r])) continue;
                    var info = StoryMedals.For(campaign[indices[r]].Id);
                    var have = expert ? info.BestExpert : info.Best;
                    string list = have == StoryMedal.None ? "none yet" : string.Join(", ", StoryMedals.All.Where(m => (have & m) != 0).Select(StoryMedals.Name));
                    menu.Details[r] = $"{menu.Details[r]} {(expert ? "EXPERT MEDALS" : "MEDALS")}: {list}.";
                }
            }
            var hints = (menu.Hints ?? Array.Empty<UIKeyHint>()).ToList();
            int at = Math.Max(0, hints.Count - 1); // before BACK
            hints.Insert(at, UIKeyHints.Key("E", "RB", "MEDALS"));
            if (StoryExpert.IsUnlocked) hints.Insert(at, UIKeyHints.Key("Q", "LB", expert ? "EXPERT ON" : "EXPERT OFF"));
            menu.Hints = hints.ToArray();
        }

        // ---------------- ship colors ----------------

        /// <summary>SHIPS screen: Q / E (LB / RB) steps the highlighted unlocked ship's hull color.</summary>
        private static bool UpdateShipColors(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command)
        {
            int step = command.PageNext ? 1 : command.PagePrevious ? -1 : 0;
            if (step == 0) return false;
            int index = Math.Clamp(meta.MenuSelection, 0, ArenaShips.Count - 1);
            var ship = ArenaShips.All[index].Ship;
            if (!ArenaShipProgress.IsUnlocked(ship) || ArenaShipColors.Unlocked().Length < 2) { VectorAudioService.PlayUiSound(UiSound.Locked); return true; }
            ArenaShipColors.Cycle(ship, step);
            VectorAudioService.PlayUiSound(UiSound.Toggle);
            return true;
        }

        /// <summary>SHIPS screen: unlocked ships show their hull color and name it in the card's rule line.</summary>
        internal static void DecorateShipColors(ref UISelectionMenuComponent menu)
        {
            var ships = ArenaShips.All;
            bool any = ArenaShipColors.Unlocked().Length > 1;
            for (int i = 0; i < ships.Length && i < (menu.EntryPreviewColors?.Length ?? 0); i++)
            {
                if (!ArenaShipProgress.IsUnlocked(ships[i].Ship)) continue;
                var palette = ArenaShipColors.Selected(ships[i].Ship);
                if (palette.Id != ArenaShipColors.Classic) menu.EntryPreviewColors[i] = ArenaShipColors.HullOf(palette, ships[i].Ship);
                if (any && menu.Details != null && i < menu.Details.Length) menu.Details[i] = $"{menu.Details[i]} COLOR: {palette.Name}.";
            }
            if (any) menu.Hints = new[] { UIKeyHints.Confirm("FLY"), UIKeyHints.Key("Q / E", "LB / RB", "COLOR"), UIKeyHints.Back() };
        }
    }
}
