using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.RunEvents.Data
{
    /// <summary>One kind of occasional run event: an id, a weight and the first level (wave, floor...) it may appear on.</summary>
    public sealed class RunEventDefinition
    {
        public string Id { get; init; } = "";
        public float Weight { get; init; } = 1f;
        public int MinLevel { get; init; }
    }

    /// <summary>
    /// Rolls occasional events for a run (a swarm wave, a blackout, a bounty...). Each eligible level has
    /// <see cref="Chance"/> of an event, never two levels in a row, never the same event twice in a row, and only events
    /// whose <see cref="RunEventDefinition.MinLevel"/> is reached. Pure: the caller passes the random (a seeded stream in
    /// a daily, so every player gets the same events) and remembers the last result. The game owns ids and effects.
    /// </summary>
    public sealed class RunEventTable
    {
        private readonly RunEventDefinition[] _events;
        public float Chance { get; }
        public int FirstLevel { get; }

        public RunEventTable(IEnumerable<RunEventDefinition> events, float chance, int firstLevel)
        {
            _events = events.ToArray();
            var ids = new HashSet<string>();
            foreach (var e in _events)
                if (string.IsNullOrEmpty(e.Id) || !ids.Add(e.Id) || e.Weight <= 0f) throw new ArgumentException($"run event '{e.Id}' is empty, repeated or weightless");
            Chance = Math.Clamp(chance, 0f, 1f);
            FirstLevel = firstLevel;
        }

        public IReadOnlyList<RunEventDefinition> All => _events;

        /// <summary>
        /// The event for <paramref name="level"/>, or null. <paramref name="lastId"/>/<paramref name="lastLevel"/> describe the
        /// previous event (null/-1 when none). Always draws exactly two numbers from <paramref name="random"/>, so a seeded
        /// stream stays in step whatever the outcome.
        /// </summary>
        public RunEventDefinition Roll(Random random, int level, string lastId, int lastLevel, bool eligible = true)
        {
            double chanceRoll = random.NextDouble();
            double pickRoll = random.NextDouble();
            if (!eligible || level < FirstLevel || (lastLevel >= 0 && level - lastLevel <= 1) || chanceRoll >= Chance) return null;
            var pool = _events.Where(e => level >= e.MinLevel && e.Id != lastId).ToArray();
            if (pool.Length == 0) return null;
            float total = pool.Sum(e => e.Weight);
            float pick = (float)pickRoll * total;
            foreach (var e in pool)
            {
                if (pick < e.Weight) return e;
                pick -= e.Weight;
            }
            return pool[^1];
        }
    }
}
