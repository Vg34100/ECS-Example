using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Achievements.Data
{
    /// <summary>One earned achievement and the local date it was earned (yyyymmdd; 0 = unknown, e.g. found in an old save).</summary>
    public class AchievementUnlock
    {
        public string Id { get; set; } = "";
        public int Date { get; set; }
    }

    /// <summary>
    /// What the player has earned, plus the game's own counters for goals no other save keeps. Properties (not fields)
    /// so it serializes with default System.Text.Json options.
    /// </summary>
    public class AchievementRecord
    {
        public List<AchievementUnlock> Unlocked { get; set; } = new();
        public Dictionary<string, int> Counters { get; set; } = new();

        /// <summary>Fixes nulls, duplicates and ids the book no longer has (pass null to keep every id).</summary>
        public void NormalizeRecord(AchievementBook book = null)
        {
            Unlocked = (Unlocked ?? new List<AchievementUnlock>())
                .Where(u => u != null && !string.IsNullOrEmpty(u.Id) && (book == null || book.Get(u.Id) != null))
                .GroupBy(u => u.Id).Select(g => g.OrderBy(u => u.Date == 0 ? int.MaxValue : u.Date).First()).ToList();
            Counters = Counters == null ? new Dictionary<string, int>()
                : Counters.Where(p => !string.IsNullOrEmpty(p.Key)).ToDictionary(p => p.Key, p => Math.Max(0, p.Value));
        }

        public bool IsUnlocked(string id) => Unlocked.Any(u => u.Id == id);
        public int UnlockDate(string id) => Unlocked.FirstOrDefault(u => u.Id == id)?.Date ?? 0;
        public int Counter(string name) => name != null && Counters.TryGetValue(name, out int v) ? v : 0;
    }
}
