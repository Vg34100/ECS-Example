using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Challenges.Data
{
    /// <summary>
    /// What the player has done across runs (saved by the game): lifetime counters (and the best single run of
    /// each, "best:kills"), completed challenge ids, and rewards granted without a challenge (e.g. kept from a save that predates the challenges). Properties (not fields) so it
    /// serializes with default System.Text.Json options. Lifetime counters also keep a per-level bucket ("kills@3") for
    /// challenges with a minimum level.
    /// </summary>
    public class ChallengeRecord
    {
        public Dictionary<string, int> Lifetime { get; set; } = new();
        public List<string> Completed { get; set; } = new();
        public List<string> Granted { get; set; } = new();

        /// <summary>Fixes nulls and duplicates after a load.</summary>
        public void NormalizeRecord()
        {
            Lifetime = Lifetime == null ? new Dictionary<string, int>() : new Dictionary<string, int>(Lifetime.Where(p => !string.IsNullOrEmpty(p.Key)).ToDictionary(p => p.Key, p => Math.Max(0, p.Value)));
            Completed = (Completed ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            Granted = (Granted ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
        }

        public bool IsCompleted(string challengeId) => Completed.Contains(challengeId);

        /// <summary>True when a completed challenge gives <paramref name="rewardId"/>, or it was granted directly.</summary>
        public bool HasReward(ChallengeBook book, string rewardId)
        {
            if (Granted.Contains(rewardId)) return true;
            var challenge = book.ForReward(rewardId);
            return challenge != null && Completed.Contains(challenge.Id);
        }

        /// <summary>Gives a reward without its challenge (migration). True the first time.</summary>
        public bool Grant(string rewardId)
        {
            if (string.IsNullOrEmpty(rewardId) || Granted.Contains(rewardId)) return false;
            Granted.Add(rewardId);
            return true;
        }

        public int LifetimeValue(string counter) => Lifetime.TryGetValue(counter, out int v) ? v : 0;

        /// <summary>Lifetime total of <paramref name="counter"/> made in runs at <paramref name="minLevel"/> or higher.</summary>
        public int LifetimeAtLevel(string counter, int minLevel)
        {
            if (minLevel <= 0) return LifetimeValue(counter);
            int total = 0;
            string prefix = counter + "@";
            foreach (var pair in Lifetime)
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(pair.Key.AsSpan(prefix.Length), out int level) && level >= minLevel)
                    total += pair.Value;
            return total;
        }

        /// <summary>The best single-run value of <paramref name="counter"/> in runs at <paramref name="minLevel"/> or higher.</summary>
        public int BestAtLevel(string counter, int minLevel)
        {
            string best = BestKey(counter);
            int value = minLevel <= 0 ? LifetimeValue(best) : 0;
            string prefix = best + "@";
            foreach (var pair in Lifetime)
                if (pair.Key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(pair.Key.AsSpan(prefix.Length), out int level) && level >= minLevel)
                    value = Math.Max(value, pair.Value);
            return value;
        }

        public static string LevelKey(string counter, int level) => counter + "@" + level;
        /// <summary>Where the best single-run value of a counter is kept.</summary>
        public static string BestKey(string counter) => "best:" + counter;
    }

    /// <summary>Counters for one run (sum and high-water alike), and the level the run is played at.</summary>
    public sealed class ChallengeRun
    {
        public int Level { get; set; }
        public Dictionary<string, int> Counters { get; } = new();
        /// <summary>Challenges completed during this run, in order (for an end-of-run summary).</summary>
        public List<string> CompletedThisRun { get; } = new();

        public ChallengeRun(int level = 0) { Level = Math.Max(0, level); }

        public int Get(string counter) => Counters.TryGetValue(counter, out int v) ? v : 0;
    }
}
