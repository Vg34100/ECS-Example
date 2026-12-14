using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Challenges.Data
{
    /// <summary>Where a challenge's counter lives: one run (resets every run) or the player's whole history.</summary>
    public enum ChallengeScope { Run, Lifetime }

    /// <summary>
    /// One challenge: reach <see cref="Target"/> on <see cref="Counter"/> (in one run, or over every run) to earn
    /// <see cref="RewardId"/>. <see cref="MinLevel"/> &gt; 0 only counts progress made in runs at that level or higher (a
    /// difficulty tier, say). Counters are plain names the game reports through <see cref="ChallengeTracker"/>: a "sum"
    /// counter (kills) or a "high-water" one (wave reached). The game owns every name, text and number.
    /// </summary>
    public sealed class ChallengeDefinition
    {
        /// <summary>Save key: never rename one that shipped.</summary>
        public string Id { get; init; } = "";
        /// <summary>What to do, in a short line ("Destroy 60 enemies in one run.").</summary>
        public string Text { get; init; } = "";
        public ChallengeScope Scope { get; init; } = ChallengeScope.Run;
        public string Counter { get; init; } = "";
        public int Target { get; init; } = 1;
        public int MinLevel { get; init; }
        /// <summary>What completing it gives (the game decides what the id means).</summary>
        public string RewardId { get; init; } = "";
        /// <summary>Optional grouping for lists (e.g. 0 = first runs, 1 = mid, 2 = late).</summary>
        public int Band { get; init; }
    }

    /// <summary>A set of challenges (one per reward at most).</summary>
    public sealed class ChallengeBook
    {
        private readonly ChallengeDefinition[] _all;

        public ChallengeBook(IEnumerable<ChallengeDefinition> challenges)
        {
            _all = challenges.ToArray();
            var ids = new HashSet<string>();
            foreach (var c in _all)
            {
                if (string.IsNullOrEmpty(c.Id) || !ids.Add(c.Id)) throw new ArgumentException($"challenge id '{c.Id}' is empty or repeated");
                if (c.Target < 1) throw new ArgumentException($"challenge '{c.Id}' needs a target of 1 or more");
            }
        }

        public IReadOnlyList<ChallengeDefinition> All => _all;
        public int Count => _all.Length;

        public ChallengeDefinition Get(string id) => _all.FirstOrDefault(c => c.Id == id);
        public ChallengeDefinition ForReward(string rewardId) => _all.FirstOrDefault(c => c.RewardId == rewardId);
    }
}
