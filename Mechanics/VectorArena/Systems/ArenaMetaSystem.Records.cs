using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Achievements.Data;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Leaderboards.Data;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// RECORDS (round 1, 2026-12-27): the home screen's RECORDS button (entry 6, bottom left, mirroring SANDBOX) opens the
    /// ACHIEVEMENTS list (screen 25); Q / E (LB / RB) flips to the LEADERBOARDS (screen 26), where left / right pages the
    /// boards (ARCADE per VOLTAGE tier, DAILY, BOSS RUSH, BLITZ). Also: recording a ranked run on its board, and the DAILY
    /// result card on the results screen.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Check findings.md before taking a screen number (25 and 26 taken 2026-12-27).</summary>
        public const int AchievementsScreen = 25, LeaderboardsScreen = 26;
        /// <summary>Home: the RECORDS corner button (after SANDBOX = 5).</summary>
        public const int HomeRecordsEntry = 6;
        public const int HomeEntryCount = 7;

        private static int _leaderboardPage;
        /// <summary>The board shown on screen 26 (index into the visible boards; clamped on read).</summary>
        internal static int LeaderboardPage { get => _leaderboardPage; set => _leaderboardPage = Math.Max(0, value); }

        internal static bool IsRecordsScreen(int screen) => screen == AchievementsScreen || screen == LeaderboardsScreen;

        // ---------------- achievements ----------------

        internal static int AchievementCount => ArenaAchievements.Book.Count;

        private static readonly Color AchievementGold = new Color(255, 213, 111);

        internal static Color AchievementColor(AchievementDefinition achievement) => achievement?.Group switch
        {
            ArenaAchievements.GroupStory => new Color(126, 225, 246),
            ArenaAchievements.GroupArcade => new Color(255, 214, 114),
            ArenaAchievements.GroupModes => new Color(176, 136, 255),
            ArenaAchievements.GroupBosses => new Color(255, 112, 104),
            ArenaAchievements.GroupSkill => new Color(117, 240, 160),
            ArenaAchievements.GroupRewrite => new Color(255, 120, 220),
            ArenaAchievements.GroupShips => new Color(140, 200, 255),
            ArenaAchievements.GroupLoadout => new Color(255, 170, 90),
            _ => AchievementGold,
        };

        private static UIPreviewShape AchievementShape(AchievementDefinition achievement) => achievement.Group switch
        {
            ArenaAchievements.GroupStory => UIPreviewShape.Diamond,
            ArenaAchievements.GroupArcade => UIPreviewShape.Hexagon,
            ArenaAchievements.GroupModes => UIPreviewShape.Octagon,
            ArenaAchievements.GroupBosses => UIPreviewShape.Bullseye,
            ArenaAchievements.GroupSkill => UIPreviewShape.Triangle,
            ArenaAchievements.GroupRewrite => UIPreviewShape.Ring,
            ArenaAchievements.GroupShips => UIPreviewShape.Pentagon,
            ArenaAchievements.GroupLoadout => UIPreviewShape.Plus,
            _ => UIPreviewShape.Star,
        };

        /// <summary>Screen 25: one row per achievement (group, title, what to do, progress pips, EARNED / LOCKED).</summary>
        internal static void FillAchievementMenu(ref UISelectionMenuComponent menu)
        {
            var list = ArenaAchievements.ScreenOrder();
            var data = ArenaAchievementProgress.Data;
            var facts = ArenaAchievementProgress.GatherFacts();
            int earned = list.Count(a => data.IsUnlocked(a.Id));
            menu.Title = "ACHIEVEMENTS";
            menu.Kicker = $"{earned} / {list.Length} EARNED";
            menu.UseUpgradeTableLayout = true;
            bool Hidden(AchievementDefinition a) => a.Secret && !data.IsUnlocked(a.Id);
            menu.Entries = list.Select(a => Hidden(a) ? "???" : a.Title).ToArray();
            menu.EntryKickers = list.Select(a =>
            {
                int date = data.UnlockDate(a.Id);
                string when = data.IsUnlocked(a.Id) ? (date > 0 ? DateSeed.Label(date) : "EARNED") : "";
                return string.IsNullOrEmpty(when) ? a.Group : $"{a.Group}  ·  {when}";
            }).ToArray();
            menu.Details = list.Select(a => Hidden(a) ? "A secret. Keep playing." : a.Text).ToArray();
            menu.EntryPreviewShapes = list.Select(AchievementShape).ToArray();
            menu.EntryPreviewColors = list.Select(a => data.IsUnlocked(a.Id) ? AchievementColor(a) : Color.Lerp(AchievementColor(a), LockedTint, .6f)).ToArray();
            menu.EntryBadges = list.Select(a => data.IsUnlocked(a.Id) ? "EARNED" : "LOCKED").ToArray();
            var pips = list.Select(a => AchievementTracker.Pips(Hidden(a) ? 0 : ArenaAchievementProgress.Progress(a, facts), a.Target, ArenaAchievements.MaxPips)).ToArray();
            menu.EntryCurrentRanks = pips.Select(p => p.filled).ToArray();
            menu.EntryMaxRanks = pips.Select(p => p.total).ToArray();
            menu.Footnote = "Arcade achievements count in ranked runs only, never in the sandbox. Everything is saved on this computer.";
            menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Key("E", "RB", "LEADERBOARDS"), UIKeyHints.Back() };
        }

        /// <summary>Home screen line under RECORDS.</summary>
        private static string RecordsSummary()
        {
            var data = ArenaAchievementProgress.Data;
            int earned = ArenaAchievements.Book.All.Count(a => data.IsUnlocked(a.Id));
            return $"ACHIEVEMENTS {earned} / {ArenaAchievements.Book.Count}  \u00B7  LOCAL LEADERBOARDS";
        }

        /// <summary>Demo: this run cleared the last demo tier (the results card says the demo ends here).</summary>
        internal static bool DemoArcadeEnd(World world)
        {
            if (!VectorDemo.On) return false;
            foreach (var entity in world.Query<ArenaRunComponent, ECS_Base.Mechanics.Difficulty.Components.DifficultyTierComponent>())
            {
                var tier = world.GetComponent<ECS_Base.Mechanics.Difficulty.Components.DifficultyTierComponent>(entity);
                return tier.Cleared && !VectorDemo.AllowsTier(tier.Tier + 1);
            }
            return false;
        }

        // ---------------- leaderboards ----------------

        internal static ArenaLeaderboards.Board CurrentBoard()
        {
            var boards = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier);
            return boards[Math.Clamp(_leaderboardPage, 0, boards.Length - 1)];
        }

        internal static int LeaderboardRowCount => Math.Max(1, ArenaLeaderboards.Data.Top(CurrentBoard().Key).Count);

        /// <summary>Steps the board page (wraps).</summary>
        internal static void StepLeaderboard(int direction)
        {
            int count = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier).Length;
            _leaderboardPage = ((Math.Clamp(_leaderboardPage, 0, count - 1) + Math.Sign(direction)) % count + count) % count;
        }

        /// <summary>"6:52" from seconds (blank for 0).</summary>
        private static string Clock(int seconds) => seconds <= 0 ? "--:--" : $"{seconds / 60}:{seconds % 60:00}";

        /// <summary>Screen 26: the top 10 of one board (score, place, date, wave, ship, time).</summary>
        internal static void FillLeaderboardMenu(ref UISelectionMenuComponent menu)
        {
            var board = CurrentBoard();
            var boards = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier);
            var top = ArenaLeaderboards.Data.Top(board.Key);
            var accent = ArenaModes.Get(board.Mode).Accent;
            menu.Title = "LEADERBOARDS";
            menu.Kicker = $"{board.Title}   {Array.FindIndex(boards, b => b.Key == board.Key) + 1} / {boards.Length}";
            menu.UseUpgradeTableLayout = true;
            menu.HideTablePips = true;
            if (top.Count == 0)
            {
                menu.Entries = new[] { "NO RUNS YET" };
                menu.EntryKickers = new[] { board.Title };
                menu.Details = new[] { board.Mode == ArenaMode.Daily ? "Finish a ranked DAILY run to set a score." : "Finish a ranked run in this mode to set a score." };
                menu.EntryPreviewShapes = new[] { UIPreviewShape.Ring };
                menu.EntryPreviewColors = new[] { Color.Lerp(accent, LockedTint, .6f) };
                menu.EntryBadges = new[] { "" };
            }
            else
            {
                menu.Entries = top.Select(e => e.Score.ToString("N0")).ToArray();
                menu.EntryKickers = top.Select((e, i) => $"#{i + 1}" + (e.Date > 0 ? $"  ·  {DateSeed.Label(e.Date)}" : "")).ToArray();
                menu.Details = top.Select(e => e.Wave > 0 || !string.IsNullOrEmpty(e.Tag)
                    ? $"WAVE {e.Wave}{(e.Loops > 0 ? $"  ·  LOOPS {e.Loops}" : "")}  ·  {(string.IsNullOrEmpty(e.Tag) ? "--" : e.Tag)}  ·  {Clock(e.Seconds)}"
                    : "Carried over from an older save: only the score was kept.").ToArray();
                menu.EntryPreviewShapes = top.Select((e, i) => i == 0 ? UIPreviewShape.Star : UIPreviewShape.Diamond).ToArray();
                menu.EntryPreviewColors = top.Select((e, i) => i == 0 ? AchievementGold : accent).ToArray();
                menu.EntryBadges = top.Select(e => e.Order == _latestOrder && board.Key == _latestBoard ? "LATEST" : "").ToArray();
            }
            menu.EntryCurrentRanks = Array.Empty<int>();
            menu.EntryMaxRanks = Array.Empty<int>();
            menu.Footnote = "Ranked runs only. Scores stay on this computer: no online boards.";
            menu.Hints = new[] { UIKeyHints.Horizontal("BOARD"), UIKeyHints.Key("Q", "LB", "ACHIEVEMENTS"), UIKeyHints.Back() };
        }

        private static string _latestBoard;
        private static long _latestOrder = -1;

        /// <summary>Input on screens 25/26: Q/E (LB/RB) flips between them, left/right pages boards. True when the screen changed.</summary>
        private static bool UpdateRecordsScreen(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command)
        {
            if (meta.FrontEndScreen == AchievementsScreen && command.PageNext)
            {
                meta.FrontEndScreen = LeaderboardsScreen; meta.MenuSelection = 0; VectorAudioService.PlayUiSound(UiSound.Tab); return true;
            }
            if (meta.FrontEndScreen == LeaderboardsScreen && command.PagePrevious)
            {
                meta.FrontEndScreen = AchievementsScreen; meta.MenuSelection = 0; VectorAudioService.PlayUiSound(UiSound.Tab); return true;
            }
            if (meta.FrontEndScreen == LeaderboardsScreen && (command.Left || command.Right))
            {
                StepLeaderboard(command.Left ? -1 : 1);
                meta.MenuSelection = 0;
                VectorAudioService.PlayUiSound(UiSound.Move);
                return true;
            }
            return false;
        }

        /// <summary>Opens the board a run of <paramref name="mode"/> at <paramref name="tier"/> lands on.</summary>
        internal static void ShowBoard(ArenaMode mode, int tier)
        {
            var boards = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier);
            int index = Array.FindIndex(boards, b => b.Key == ArenaLeaderboards.KeyFor(mode, tier));
            _leaderboardPage = Math.Max(0, index);
        }

        /// <summary>Settle time (ranked runs only): puts the run on its board and remembers where it landed.</summary>
        private static void RecordLeaderboard(World world)
        {
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            var mode = ArenaModeRun.Mode(world);
            int tier = ArenaVoltageRun.ActiveTier(world);
            int day = mode == ArenaMode.Daily ? ArenaModeRun.PendingDay(world) : DateSeed.Today();
            var entry = new LeaderboardEntry
            {
                Score = run.Score, Date = day, Wave = run.Wave, Tag = ArenaShips.Get(ArenaShips.Of(world)).Name,
                Seconds = (int)run.ElapsedTime, Seed = mode == ArenaMode.Daily ? day : 0,
            };
            entry.Loops = ArenaFinale.LoopsCompleted(world); // vr2-finale: loops completed in this run
            var data = ArenaLeaderboards.Data;
            int place = ArenaLeaderboards.Submit(data, mode, tier, entry);
            world.AddComponent(runEntity, new ArenaLeaderboardResultComponent(ArenaLeaderboards.KeyFor(mode, tier), place));
            if (place > 0)
            {
                _latestBoard = ArenaLeaderboards.KeyFor(mode, tier);
                _latestOrder = entry.Order;
                ShowBoard(mode, tier);
                ArenaLeaderboards.Persist();
            }
            Console.WriteLine($"[leaderboard] {ArenaLeaderboards.KeyFor(mode, tier)} score {run.Score}: " + (place > 0 ? $"place {place}" : "off the board"));
        }

        /// <summary>The results line for the board ("#3 ON THE ARCADE BOARD"), or null.</summary>
        internal static string LeaderboardLine(World world)
        {
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out _)) return null;
            if (!world.TryGetComponent<ArenaLeaderboardResultComponent>(runEntity, out var result) || result.Place <= 0) return null;
            var board = ArenaLeaderboards.Boards().FirstOrDefault(b => b.Key == result.Board);
            return $"#{result.Place} ON THE {board.Title ?? "ARCADE"} BOARD";
        }

        /// <summary>
        /// The DAILY result card for the results screen: date, seed, ship, score, wave and the share code (ranked runs; a
        /// practice run says so instead of a code). Empty outside a DAILY.
        /// </summary>
        internal static (string[] labels, string[] values, string code) DailyResultCard(World world, in ArenaRunComponent run)
        {
            if (ArenaModeRun.Mode(world) != ArenaMode.Daily) return (Array.Empty<string>(), Array.Empty<string>(), null);
            int day = ArenaModeRun.PendingDay(world);
            var ship = ArenaShips.Of(world);
            bool practice = ArenaModeRun.IsPractice(world);
            var labels = new[] { "DATE", "SEED", "SHIP", "SCORE", "WAVE" };
            var values = new[] { DateSeed.Label(day), ArenaLeaderboards.SeedLabel(day), ArenaShips.Get(ship).Name, run.Score.ToString("N0"), run.Wave.ToString() };
            string code = practice ? "PRACTICE RUN: NO CODE" : ArenaLeaderboards.ShareCode(day, run.Score, run.Wave, ship);
            return (labels, values, code);
        }
    }
}
