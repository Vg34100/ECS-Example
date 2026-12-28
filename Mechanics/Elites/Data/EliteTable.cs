using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Elites.Data
{
    /// <summary>One elite trait: an id (the game decides what it does), a weight and the first level it can roll on.</summary>
    public sealed class EliteTraitDefinition
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public float Weight { get; init; } = 1f;
        public int MinLevel { get; init; }
    }

    /// <summary>
    /// Elite rolls: whether a freshly spawned enemy becomes an elite (<see cref="ChanceAt"/>: zero before
    /// <see cref="FirstLevel"/>, then growing by <see cref="ChancePerLevel"/> up to <see cref="MaxChance"/>) and which one
    /// extra trait it gets. Pure and deterministic for a given random; the game applies the trait and draws the aura.
    /// </summary>
    public sealed class EliteTable
    {
        private readonly EliteTraitDefinition[] _traits;
        public int FirstLevel { get; init; }
        public float BaseChance { get; init; }
        public float ChancePerLevel { get; init; }
        public float MaxChance { get; init; } = 1f;

        public EliteTable(IEnumerable<EliteTraitDefinition> traits)
        {
            _traits = traits.ToArray();
            if (_traits.Length == 0 || _traits.Any(t => t.Weight <= 0f)) throw new ArgumentException("an elite table needs weighted traits");
            if (_traits.Select(t => t.Id).Distinct().Count() != _traits.Length) throw new ArgumentException("elite trait ids repeat");
        }

        public IReadOnlyList<EliteTraitDefinition> Traits => _traits;

        public float ChanceAt(int level) =>
            level < FirstLevel ? 0f : Math.Min(MaxChance, BaseChance + ChancePerLevel * (level - FirstLevel));

        /// <summary>True (with a trait) when the roll makes an elite. Always draws two numbers.</summary>
        public bool TryRoll(Random random, int level, out EliteTraitDefinition trait, float chanceScale = 1f)
        {
            double chanceRoll = random.NextDouble();
            double traitRoll = random.NextDouble();
            trait = null;
            if (chanceRoll >= ChanceAt(level) * chanceScale) return false;
            trait = PickTrait(traitRoll, level);
            return trait != null;
        }

        /// <summary>A trait for <paramref name="level"/> from a 0..1 roll (an elite made by other rules still gets one).</summary>
        public EliteTraitDefinition PickTrait(double roll, int level)
        {
            var pool = _traits.Where(t => level >= t.MinLevel).ToArray();
            if (pool.Length == 0) pool = _traits;
            float total = pool.Sum(t => t.Weight);
            float pick = (float)roll * total;
            foreach (var t in pool)
            {
                if (pick < t.Weight) return t;
                pick -= t.Weight;
            }
            return pool[^1];
        }
    }
}
