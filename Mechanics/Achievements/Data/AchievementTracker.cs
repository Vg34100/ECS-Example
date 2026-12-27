using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Achievements.Data
{
    /// <summary>
    /// Counts and unlocks. <see cref="Add"/> / <see cref="Max"/> keep the record's own counters (sum and high-water);
    /// <see cref="Evaluate"/> unlocks every achievement whose progress (from the game's function) reached its target and
    /// returns the newly earned ones once, telling every <see cref="AchievementBackends"/> backend. Calls lock on the record.
    /// </summary>
    public static class AchievementTracker
    {
        public static void Add(AchievementRecord record, string counter, int amount = 1)
        {
            if (record == null || string.IsNullOrEmpty(counter) || amount <= 0) return;
            lock (record) record.Counters[counter] = record.Counter(counter) + amount;
        }

        public static void Max(AchievementRecord record, string counter, int value)
        {
            if (record == null || string.IsNullOrEmpty(counter) || value <= 0) return;
            lock (record) if (value > record.Counter(counter)) record.Counters[counter] = value;
        }

        /// <summary>Progress clamped to 0..Target (Target once earned).</summary>
        public static int Progress(AchievementDefinition achievement, AchievementRecord record, Func<AchievementDefinition, int> progress)
        {
            if (achievement == null) return 0;
            if (record != null && record.IsUnlocked(achievement.Id)) return achievement.Target;
            int value = progress == null ? 0 : progress(achievement);
            return Math.Clamp(value, 0, achievement.Target);
        }

        /// <summary>
        /// Unlocks what is reached, dated <paramref name="date"/> (yyyymmdd; 0 = unknown). Returns the newly earned ones in
        /// book order. With <paramref name="notify"/> false (a silent catch-up from old saves) backends still hear about them,
        /// since a platform must know; only the game's own toast is the caller's business.
        /// </summary>
        public static List<AchievementDefinition> Evaluate(AchievementBook book, AchievementRecord record, Func<AchievementDefinition, int> progress, int date, bool notify = true)
        {
            var earned = new List<AchievementDefinition>();
            if (book == null || record == null || progress == null) return earned;
            lock (record)
            {
                foreach (var achievement in book.All)
                {
                    if (record.IsUnlocked(achievement.Id)) continue;
                    int value;
                    try { value = progress(achievement); }
                    catch (Exception e) { Console.WriteLine($"[achievement] {achievement.Id} progress failed: {e.Message}"); continue; }
                    if (value < achievement.Target) continue;
                    record.Unlocked.Add(new AchievementUnlock { Id = achievement.Id, Date = date });
                    earned.Add(achievement);
                }
            }
            foreach (var achievement in earned) AchievementBackends.Report(achievement.Id, notify);
            return earned;
        }

        /// <summary>Progress as whole segmented pips: at most <paramref name="maxPips"/> segments, lit only once their share is reached.</summary>
        public static (int filled, int total) Pips(int progress, int target, int maxPips = 5)
        {
            target = Math.Max(1, target);
            int total = Math.Clamp(target, 1, Math.Max(1, maxPips));
            int filled = (int)Math.Floor(Math.Clamp(progress, 0, target) * (double)total / target);
            return (filled, total);
        }
    }

    /// <summary>
    /// A platform that mirrors unlocks (Steamworks later: SetAchievement(id) + StoreStats()). None today: everything is local.
    /// </summary>
    public interface IAchievementBackend
    {
        /// <param name="id">The achievement id (= the platform API name).</param>
        /// <param name="live">False when it was found in an old save rather than earned just now.</param>
        void Unlocked(string id, bool live);
    }

    /// <summary>The registered backends (empty by default). Registering the same instance twice is ignored.</summary>
    public static class AchievementBackends
    {
        private static readonly List<IAchievementBackend> _backends = new();
        private static readonly object Gate = new();

        public static void Register(IAchievementBackend backend) { lock (Gate) if (backend != null && !_backends.Contains(backend)) _backends.Add(backend); }
        public static void Unregister(IAchievementBackend backend) { lock (Gate) _backends.Remove(backend); }

        internal static void Report(string id, bool live)
        {
            IAchievementBackend[] list;
            lock (Gate) list = _backends.ToArray();
            foreach (var backend in list)
            {
                try { backend.Unlocked(id, live); }
                catch (Exception e) { Console.WriteLine($"[achievement] backend failed for {id}: {e.Message}"); }
            }
        }
    }
}
