using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.RunModes.Data
{
    /// <summary>
    /// Save data for a once-a-day challenge: the day of the last ranked attempt (one per day; later runs that day are
    /// practice) and the best score per day (yyyymmdd keys), trimmed to the most recent days. Serializable as properties.
    /// </summary>
    public sealed class DailyRecord
    {
        /// <summary>Day (yyyymmdd) of the last ranked attempt, 0 = never.</summary>
        public int RankedDay { get; set; }
        public Dictionary<string, int> Bests { get; set; } = new Dictionary<string, int>();

        public void Normalize(int keepDays)
        {
            Bests ??= new Dictionary<string, int>();
            Bests = Bests.Where(p => int.TryParse(p.Key, out _) && p.Value > 0)
                .OrderByDescending(p => int.Parse(p.Key)).Take(Math.Max(1, keepDays)).ToDictionary(p => p.Key, p => p.Value);
        }

        /// <summary>The day's ranked attempt is still available.</summary>
        public bool HasRankedAttempt(int day) => RankedDay != day;

        /// <summary>Starts a run on <paramref name="day"/>: true (and the attempt is used) when it is the day's ranked one.</summary>
        public bool TryStartRanked(int day)
        {
            if (!HasRankedAttempt(day)) return false;
            RankedDay = day;
            return true;
        }

        public int Best(int day) => Bests != null && Bests.TryGetValue(DateSeed.Key(day), out int best) ? best : 0;

        /// <summary>Records a ranked score for <paramref name="day"/>. True when it is the day's best.</summary>
        public bool RecordScore(int day, int score, int keepDays)
        {
            if (score <= Best(day)) return false;
            Bests[DateSeed.Key(day)] = score;
            Normalize(keepDays);
            return true;
        }
    }
}
