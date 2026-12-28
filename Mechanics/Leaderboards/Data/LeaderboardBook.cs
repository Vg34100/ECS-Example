using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Leaderboards.Data
{
    /// <summary>
    /// One finished run on a local leaderboard. <see cref="Date"/> is yyyymmdd (0 = unknown, e.g. a best score carried over
    /// from a save that only kept the number); <see cref="Tag"/> is the game's own short label (a ship name), <see cref="Seed"/>
    /// an optional run seed. Properties so it serializes with default System.Text.Json options.
    /// </summary>
    public class LeaderboardEntry
    {
        public int Score { get; set; }
        public int Date { get; set; }
        public int Wave { get; set; }
        /// <summary>Loops completed in the run (0 = none; older files without it load as 0).</summary>
        public int Loops { get; set; }
        public string Tag { get; set; } = "";
        public int Seconds { get; set; }
        public int Seed { get; set; }
        /// <summary>Order of submission (breaks score ties: the older run keeps the higher place).</summary>
        public long Order { get; set; }
        /// <summary>
        /// Optional short ids the game owns describing the run (e.g. the weapons used). Older files have none (an empty list
        /// after load).
        /// </summary>
        public List<string> Parts { get; set; } = new();
    }

    /// <summary>
    /// Local top-N tables keyed by board name ("arcade@3", "daily"). <see cref="Submit"/> keeps each board sorted by score
    /// (ties: the earlier run first) and at most <see cref="Size"/> long, and says the place the run took (1-based, 0 = off
    /// the board). No network: the game decides which boards exist and what a run is worth.
    /// </summary>
    public class LeaderboardBook
    {
        public const int DefaultSize = 10;
        public int Size { get; set; } = DefaultSize;
        public Dictionary<string, List<LeaderboardEntry>> Boards { get; set; } = new();
        public long NextOrder { get; set; } = 1;

        public IReadOnlyList<LeaderboardEntry> Top(string board) =>
            board != null && Boards.TryGetValue(board, out var list) ? list : (IReadOnlyList<LeaderboardEntry>)Array.Empty<LeaderboardEntry>();

        /// <summary>Adds <paramref name="entry"/> if it makes the board. Returns its place (1..Size) or 0. Scores of 0 or less never count.</summary>
        public int Submit(string board, LeaderboardEntry entry)
        {
            if (string.IsNullOrEmpty(board) || entry == null || entry.Score <= 0) return 0;
            int size = Math.Max(1, Size);
            if (!Boards.TryGetValue(board, out var list)) Boards[board] = list = new List<LeaderboardEntry>();
            entry.Order = NextOrder++;
            int index = list.FindIndex(e => entry.Score > e.Score);
            if (index < 0) index = list.Count;
            if (index >= size) return 0;
            list.Insert(index, entry);
            if (list.Count > size) list.RemoveRange(size, list.Count - size);
            return index + 1;
        }

        /// <summary>Best score on a board (0 when empty).</summary>
        public int Best(string board) => Top(board).Count > 0 ? Top(board)[0].Score : 0;

        /// <summary>Fixes nulls, order and lengths after a load.</summary>
        public void Normalize()
        {
            Size = Size <= 0 ? DefaultSize : Size;
            var boards = new Dictionary<string, List<LeaderboardEntry>>();
            long maxOrder = 0;
            foreach (var pair in Boards ?? new Dictionary<string, List<LeaderboardEntry>>())
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null) continue;
                var list = pair.Value.Where(e => e != null && e.Score > 0).OrderByDescending(e => e.Score).ThenBy(e => e.Order).Take(Size).ToList();
                foreach (var e in list) { e.Tag ??= ""; e.Parts ??= new List<string>(); e.Wave = Math.Max(0, e.Wave); e.Seconds = Math.Max(0, e.Seconds); maxOrder = Math.Max(maxOrder, e.Order); }
                if (list.Count > 0) boards[pair.Key] = list;
            }
            Boards = boards;
            NextOrder = Math.Max(NextOrder, maxOrder + 1);
        }
    }
}
