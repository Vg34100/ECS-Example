using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Challenges.Data
{
    /// <summary>
    /// Feeds counters and checks challenges. <see cref="Add"/> is a "sum" counter (kills: run total and lifetime total),
    /// <see cref="Max"/> a "high-water" one (wave reached: the best in this run and the best ever). Progress is
    /// clamped to the target; <see cref="Evaluate"/> marks newly reached challenges completed and returns them once.
    /// Calls lock on the record (a game may report from several systems; tests run worlds in parallel).
    /// </summary>
    public static class ChallengeTracker
    {
        public static void Add(ChallengeRecord record, ChallengeRun run, string counter, int amount = 1)
        {
            if (record == null || run == null || string.IsNullOrEmpty(counter) || amount <= 0) return;
            lock (record)
            {
                run.Counters[counter] = run.Get(counter) + amount;
                record.Lifetime[counter] = record.LifetimeValue(counter) + amount;
                if (run.Level > 0)
                {
                    string key = ChallengeRecord.LevelKey(counter, run.Level);
                    record.Lifetime[key] = record.LifetimeValue(key) + amount;
                }
                KeepBest(record, run, counter);
            }
        }

        public static void Max(ChallengeRecord record, ChallengeRun run, string counter, int value)
        {
            if (record == null || run == null || string.IsNullOrEmpty(counter) || value <= 0) return;
            lock (record)
            {
                if (value > run.Get(counter)) run.Counters[counter] = value;
                if (value > record.LifetimeValue(counter)) record.Lifetime[counter] = value;
                if (run.Level > 0)
                {
                    string key = ChallengeRecord.LevelKey(counter, run.Level);
                    if (value > record.LifetimeValue(key)) record.Lifetime[key] = value;
                }
                KeepBest(record, run, counter);
            }
        }

        /// <summary>Keeps the best single-run value of <paramref name="counter"/> (overall and for the run's level).</summary>
        private static void KeepBest(ChallengeRecord record, ChallengeRun run, string counter)
        {
            int value = run.Get(counter);
            string best = ChallengeRecord.BestKey(counter);
            if (value > record.LifetimeValue(best)) record.Lifetime[best] = value;
            string level = ChallengeRecord.LevelKey(best, run.Level);
            if (run.Level > 0 && value > record.LifetimeValue(level)) record.Lifetime[level] = value;
        }

        /// <summary>
        /// Progress toward <paramref name="challenge"/>, 0..Target (Target once completed). Lifetime challenges read the
        /// record; run challenges the best of <paramref name="run"/> (when its level counts) and the best earlier run.
        /// </summary>
        public static int Progress(ChallengeDefinition challenge, ChallengeRecord record, ChallengeRun run)
        {
            if (challenge == null || record == null) return 0;
            lock (record)
            {
                if (record.IsCompleted(challenge.Id)) return challenge.Target;
                int value = challenge.Scope == ChallengeScope.Lifetime
                    ? record.LifetimeAtLevel(challenge.Counter, challenge.MinLevel)
                    : Math.Max(run != null && run.Level >= challenge.MinLevel ? run.Get(challenge.Counter) : 0, record.BestAtLevel(challenge.Counter, challenge.MinLevel));
                return Math.Clamp(value, 0, challenge.Target);
            }
        }

        /// <summary>Marks every challenge whose target is reached as completed; returns the ones completed by this call.</summary>
        public static List<ChallengeDefinition> Evaluate(ChallengeBook book, ChallengeRecord record, ChallengeRun run)
        {
            var completed = new List<ChallengeDefinition>();
            if (book == null || record == null) return completed;
            lock (record)
            {
                foreach (var challenge in book.All)
                {
                    if (record.IsCompleted(challenge.Id) || Progress(challenge, record, run) < challenge.Target) continue;
                    record.Completed.Add(challenge.Id);
                    run?.CompletedThisRun.Add(challenge.Id);
                    completed.Add(challenge);
                }
            }
            return completed;
        }

        /// <summary>
        /// Progress as segmented pips: at most <paramref name="maxPips"/> segments (fewer for small targets), filled in
        /// whole segments (a segment lights only once its share is reached).
        /// </summary>
        public static (int filled, int total) Pips(int progress, int target, int maxPips = 5)
        {
            target = Math.Max(1, target);
            int total = Math.Clamp(target, 1, Math.Max(1, maxPips));
            int filled = (int)Math.Floor(Math.Clamp(progress, 0, target) * (double)total / target);
            return (filled, total);
        }
    }
}
