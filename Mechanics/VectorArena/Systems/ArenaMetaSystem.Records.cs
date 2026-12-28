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

            // Round 2: the records layout (shared header, group bars on the left, the list on the right).
            menu.UseUpgradeTableLayout = false;
            menu.UseRecordsLayout = true;
            var groups = ArenaAchievements.Groups.Where(g => list.Any(a => a.Group == g)).ToArray();
            int selected = Math.Clamp(menu.SelectedIndex, 0, Math.Max(0, list.Length - 1));
            var view = RecordsHeader(0, AchievementsScreen.ToString());
            view.Mode = UIRecordsMode.List;
            view.GroupNames = groups;
            view.GroupDone = groups.Select(g => list.Count(a => a.Group == g && data.IsUnlocked(a.Id))).ToArray();
            view.GroupTotals = groups.Select(g => list.Count(a => a.Group == g)).ToArray();
            view.GroupColors = groups.Select(g => AchievementColor(new AchievementDefinition { Group = g })).ToArray();
            view.GroupFocus = list.Length > 0 ? Array.IndexOf(groups, list[selected].Group) : -1;
            view.TotalLabel = "ACHIEVEMENTS EARNED";
            view.TotalDone = earned;
            view.Total = list.Length;
            menu.Records = view;
        }

        // ---------------- records header (round 2) ----------------

        private static string _recordsShown;
        /// <summary>FLASHES = REDUCED (set by the screen's input pass from the meta component): the entry animation only fades.</summary>
        private static bool _recordsCalm;
        private static float _recordsAge;

        /// <summary>The shared RECORDS header; <paramref name="shownKey"/> restarts the entry animation when it changes.</summary>
        private static UIRecordsView RecordsHeader(int page, string shownKey)
        {
            if (_recordsShown != shownKey) { _recordsShown = shownKey; _recordsAge = 0f; }
            else _recordsAge += 1f / 60f;
            return new UIRecordsView
            {
                Title = "RECORDS",
                PageTabs = new[] { "ACHIEVEMENTS", "LEADERBOARDS" },
                PageTab = page,
                PagePrevKey = UIKeyHints.Gamepad ? "LB" : "Q",
                PageNextKey = UIKeyHints.Gamepad ? "RB" : "E",
                Age = _recordsAge,
                Calm = _recordsCalm,
                Step = -1,
                GroupFocus = -1,
            };
        }

        /// <summary>Pointer on screens 25 / 26: a row, a page tab (UIRecordsGeometry.PageTabId + i), a board tab or a tier chip.</summary>
        internal static int FindRecordsPointer(int screen, int selected, Point point)
        {
            if (screen == AchievementsScreen) return UIRecordsGeometry.FindList(Screen, selected, AchievementCount, 2, point);
            var (tabs, steps) = BoardTabsAndSteps();
            int rows = Math.Min(UIRecordsGeometry.BoardRows, ArenaLeaderboards.Data.Top(CurrentBoard().Key).Count);
            return UIRecordsGeometry.FindBoard(Screen, rows, tabs.Length, steps.Length, 2, point);
        }

        private static readonly ArenaMode[] BoardModes = { ArenaMode.Arcade, ArenaMode.Daily, ArenaMode.BossRush, ArenaMode.Blitz };

        /// <summary>The board tabs (modes with a visible board) and the ARCADE tiers with a visible board.</summary>
        private static (ArenaMode[] tabs, int[] tiers) BoardTabsAndSteps()
        {
            var boards = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier);
            var tabs = BoardModes.Where(m => boards.Any(b => b.Mode == m)).ToArray();
            var tiers = boards.Where(b => b.Mode == ArenaMode.Arcade).Select(b => b.Tier).ToArray();
            return (tabs, tiers);
        }

        /// <summary>Opens the first visible board of <paramref name="mode"/> (ARCADE: <paramref name="tier"/>, else the highest visible tier).</summary>
        internal static void ShowBoardTab(ArenaMode mode, int tier = -1)
        {
            var boards = ArenaLeaderboards.VisibleBoards(ArenaArcadeProgress.Data.Voltage.UnlockedTier);
            int index = mode == ArenaMode.Arcade && tier >= 0
                ? Array.FindIndex(boards, b => b.Mode == mode && b.Tier == tier)
                : Array.FindLastIndex(boards, b => b.Mode == mode);
            if (index >= 0) _leaderboardPage = index;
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
            menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Horizontal("BOARD"), UIKeyHints.Key("Q", "LB", "ACHIEVEMENTS"), UIKeyHints.Back() };

            // Round 2: the records layout (mode tabs, VOLTAGE strip, podium, list, run details).
            menu.UseUpgradeTableLayout = false;
            menu.UseRecordsLayout = true;
            var view = RecordsHeader(1, board.Key);
            view.Mode = UIRecordsMode.Board;
            var (tabs, tiers) = BoardTabsAndSteps();
            view.BoardTabs = tabs.Select(m => m == ArenaMode.Arcade ? "ARCADE" : ArenaModes.Get(m).Name).ToArray();
            view.BoardTabAccents = tabs.Select(m => ArenaModes.Get(m).Accent).ToArray();
            view.BoardTab = Array.IndexOf(tabs, board.Mode);
            if (board.Mode == ArenaMode.Arcade && tiers.Length > 1)
            {
                view.StepLabel = "VOLTAGE";
                view.Steps = tiers.Select(t => t.ToString()).ToArray();
                view.Step = Array.IndexOf(tiers, board.Tier);
            }
            view.BoardTitle = board.Title;
            view.BoardAccent = accent;
            view.EmptyTitle = "NO RUNS YET";
            view.EmptyText = menu.Details.Length > 0 && top.Count == 0 ? menu.Details[0] : "";
            view.Footnote = "Ranked runs only. Saved on this computer.";
            view.Rows = BoardRows(board, top);
            menu.Records = view;
        }

        /// <summary>One drawable row per run: ship, loadout, facts, gap to the best, LATEST / NEW BEST.</summary>
        internal static UIBoardRow[] BoardRows(ArenaLeaderboards.Board board, System.Collections.Generic.IReadOnlyList<LeaderboardEntry> top)
        {
            var rows = new UIBoardRow[Math.Min(top.Count, UIRecordsGeometry.BoardRows)];
            if (rows.Length == 0) return rows;
            int best = top[0].Score;
            long newest = top.Max(e => e.Order);
            bool sessionRun = board.Key == _latestBoard && top.Any(e => e.Order == _latestOrder);
            for (int i = 0; i < rows.Length; i++)
            {
                var e = top[i];
                var ship = ArenaShips.All.FirstOrDefault(d => string.Equals(d.Name, e.Tag, StringComparison.OrdinalIgnoreCase));
                bool carried = e.Wave <= 0 && string.IsNullOrEmpty(e.Tag);
                bool isNewest = e.Order == newest && !carried && top.Count > 1 && !sessionRun;
                bool latestThisSession = e.Order == _latestOrder && board.Key == _latestBoard;
                string delta;
                if (i > 0) delta = $"-{best - e.Score:N0}";
                else
                {
                    var older = top.Where(o => o.Order < e.Order).Select(o => o.Score).DefaultIfEmpty(0).Max();
                    delta = (isNewest || latestThisSession) && older > 0 ? $"NEW BEST +{e.Score - older:N0}" : "BEST";
                }
                var labels = new System.Collections.Generic.List<string> { "WAVE", "TIME", "DATE" };
                var values = new System.Collections.Generic.List<string>
                {
                    e.Wave > 0 ? e.Wave.ToString() : "--", e.Seconds > 0 ? Clock(e.Seconds) : "--", e.Date > 0 ? DateSeed.Label(e.Date) : "--"
                };
                string summary = carried ? "SCORE ONLY" : string.Join("  \u00B7  ", new[] { e.Wave > 0 ? $"WAVE {e.Wave}" : null, e.Seconds > 0 ? Clock(e.Seconds) : null }.Where(t => t != null));
                if (board.Mode == ArenaMode.Daily && e.Seed > 0) { labels.Add("SEED"); values.Add(ArenaLeaderboards.SeedLabel(e.Seed)); }
                var (icons, colors, names) = LoadoutIcons(e.Parts);
                rows[i] = new UIBoardRow
                {
                    Place = i + 1,
                    Score = e.Score.ToString("N0"),
                    Name = string.IsNullOrEmpty(e.Tag) ? "--" : e.Tag,
                    Outline = ship?.Outline,
                    Accent = ship?.Accent ?? new Color(205, 216, 232),
                    Summary = summary,
                    FactLabels = labels.ToArray(),
                    FactValues = values.ToArray(),
                    Icons = icons, IconColors = colors, IconNames = names,
                    Delta = delta,
                    Badge = latestThisSession ? "LATEST" : "",
                    Highlight = latestThisSession || isNewest,
                    Note = carried ? "Carried over from an older save: only the score was kept." : null,
                };
            }
            return rows;
        }

        /// <summary>Leaderboard <see cref="LeaderboardEntry.Parts"/> for a loadout: "W:SpreadShot", "W:RayGun", "A:Bomb".</summary>
        public static System.Collections.Generic.List<string> BoardLoadoutParts(ArenaLoadoutWeapon primary, ArenaLoadoutWeapon secondary, ArenaLoadoutAbility ability) =>
            new() { "W:" + primary, "W:" + secondary, "A:" + ability };

        /// <summary>Icons, colors and names for the parts this game wrote (unknown ids are skipped).</summary>
        internal static (UIPreviewShape[] icons, Color[] colors, string[] names) LoadoutIcons(System.Collections.Generic.IReadOnlyList<string> parts)
        {
            var icons = new System.Collections.Generic.List<UIPreviewShape>();
            var colors = new System.Collections.Generic.List<Color>();
            var names = new System.Collections.Generic.List<string>();
            foreach (var part in parts ?? (System.Collections.Generic.IReadOnlyList<string>)Array.Empty<string>())
            {
                if (part == null || part.Length < 3) continue;
                string id = part.Substring(2);
                if (part.StartsWith("W:") && Enum.TryParse(id, out ArenaLoadoutWeapon weapon) && Enum.IsDefined(weapon))
                { icons.Add(WeaponPreview(weapon)); colors.Add(ArenaLoadouts.Weapon(weapon).Color); names.Add(ArenaLoadouts.Weapon(weapon).Name); }
                else if (part.StartsWith("A:") && Enum.TryParse(id, out ArenaLoadoutAbility ability) && Enum.IsDefined(ability))
                { icons.Add(AbilityPreview(ability)); colors.Add(AbilityColor(ability)); names.Add(ArenaLoadouts.Ability(ability).Name); }
            }
            return (icons.ToArray(), colors.ToArray(), names.ToArray());
        }

        private static string _latestBoard;
        private static long _latestOrder = -1;

        /// <summary>Footage only (VectorScreenTour.SeedSampleBoards): treat this run as the one just played.</summary>
        internal static void NoteLatestForFootage(string board, long order) { _latestBoard = board; _latestOrder = order; }

        /// <summary>
        /// Input on screens 25/26: Q/E (LB/RB) or a click on a header tab flips between them, left/right pages boards, a
        /// click on a mode tab or a VOLTAGE chip opens that board. True when the screen or board changed.
        /// </summary>
        private static bool UpdateRecordsScreen(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, int clicked = -1)
        {
            _recordsCalm = meta.ReducedFlashing;
            if (clicked >= UIRecordsGeometry.PageTabId && clicked < UIRecordsGeometry.PageTabId + 2)
            {
                int target = clicked == UIRecordsGeometry.PageTabId ? AchievementsScreen : LeaderboardsScreen;
                if (meta.FrontEndScreen == target) return false;
                meta.FrontEndScreen = target; meta.MenuSelection = 0; VectorAudioService.PlayUiSound(UiSound.Tab); return true;
            }
            if (meta.FrontEndScreen == LeaderboardsScreen && clicked >= UIRecordsGeometry.BoardTabId && clicked < UIRecordsGeometry.StepId)
            {
                var (tabs, _) = BoardTabsAndSteps();
                int tab = clicked - UIRecordsGeometry.BoardTabId;
                if (tab < tabs.Length && tabs[tab] != CurrentBoard().Mode) { ShowBoardTab(tabs[tab]); meta.MenuSelection = 0; VectorAudioService.PlayUiSound(UiSound.Tab); return true; }
                return false;
            }
            if (meta.FrontEndScreen == LeaderboardsScreen && clicked >= UIRecordsGeometry.StepId && clicked < UIRecordsGeometry.PageTabId)
            {
                var (_, tiers) = BoardTabsAndSteps();
                int step = clicked - UIRecordsGeometry.StepId;
                if (step < tiers.Length) { ShowBoardTab(ArenaMode.Arcade, tiers[step]); meta.MenuSelection = 0; VectorAudioService.PlayUiSound(UiSound.Move); return true; }
                return false;
            }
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
            foreach (var loadoutEntity in world.Query<ArenaLoadoutComponent>())
            {
                var loadout = world.GetComponent<ArenaLoadoutComponent>(loadoutEntity);
                entry.Parts = BoardLoadoutParts(loadout.Primary, loadout.Secondary, loadout.Ability);
                break;
            }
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
