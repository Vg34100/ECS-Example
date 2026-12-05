using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Data;

namespace ECS_Base.Mechanics.Difficulty.Data
{
    /// <summary>One rung of a <see cref="DifficultyLadder"/>: a name, a one-line description and the stat effects it adds.</summary>
    public sealed record DifficultyTier(string Name, string Text, StatModifier[] Effects);

    /// <summary>
    /// A "Heat"-style difficulty ladder: tier 0 is the base game and every tier above adds its own modifier on top of all the
    /// tiers below it. Beating tier n unlocks tier n + 1. Rewards and score scale linearly with the tier. Stat ids and
    /// numbers belong to the prototype.
    /// </summary>
    public sealed class DifficultyLadder
    {
        private readonly DifficultyTier[] _tiers;

        /// <param name="tiers">Tiers 1..N in order (tier 0 is implicit: no effects).</param>
        public DifficultyLadder(IReadOnlyList<DifficultyTier> tiers, float rewardPerTier, float scorePerTier)
        {
            _tiers = new DifficultyTier[tiers.Count];
            for (int i = 0; i < tiers.Count; i++) _tiers[i] = tiers[i];
            RewardPerTier = rewardPerTier;
            ScorePerTier = scorePerTier;
        }

        public int MaxTier => _tiers.Length;
        public float RewardPerTier { get; }
        public float ScorePerTier { get; }

        /// <summary>The modifier tier <paramref name="tier"/> adds (1..MaxTier), or null for tier 0.</summary>
        public DifficultyTier Tier(int tier) => tier >= 1 && tier <= _tiers.Length ? _tiers[tier - 1] : null;

        public int Clamp(int tier) => Math.Clamp(tier, 0, MaxTier);

        /// <summary>A stat at <paramref name="tier"/>: the effects of tiers 1..tier applied in order to <paramref name="baseValue"/>.</summary>
        public float Resolve(int tier, string statId, float baseValue)
        {
            float value = baseValue;
            int top = Clamp(tier);
            for (int t = 0; t < top; t++)
            {
                var effects = _tiers[t].Effects;
                if (effects == null) continue;
                for (int e = 0; e < effects.Length; e++)
                    if (effects[e].StatId == statId) value = effects[e].ApplyTo(value);
            }
            return value;
        }

        public float RewardMultiplier(int tier) => 1f + RewardPerTier * Clamp(tier);
        public float ScoreMultiplier(int tier) => 1f + ScorePerTier * Clamp(tier);

        /// <summary>Base reward scaled by the tier, rounded to the nearest whole unit.</summary>
        public int ScaleReward(int baseReward, int tier) => baseReward <= 0 ? baseReward : (int)MathF.Round(baseReward * RewardMultiplier(tier));

        public static bool IsUnlocked(int unlockedTier, int tier) => tier >= 0 && tier <= unlockedTier;

        /// <summary>Clearing <paramref name="clearedTier"/> unlocks the next tier if it is the highest unlocked one. True when it did.</summary>
        public bool TryUnlockNext(ref int unlockedTier, int clearedTier)
        {
            if (clearedTier != unlockedTier || unlockedTier >= MaxTier) return false;
            unlockedTier++;
            return true;
        }

        /// <summary>Selector step: moves <paramref name="selected"/> by <paramref name="direction"/> within the unlocked tiers.</summary>
        public int Step(int selected, int direction, int unlockedTier) => Math.Clamp(selected + Math.Sign(direction), 0, Math.Clamp(unlockedTier, 0, MaxTier));
    }

    /// <summary>
    /// What a player has achieved on a ladder: highest unlocked tier, the tier picked for the next run, best score per tier.
    /// Plain data so a prototype can save it however it likes.
    /// </summary>
    public sealed class DifficultyRecord
    {
        public int UnlockedTier { get; set; }
        public int SelectedTier { get; set; }
        public int[] BestScores { get; set; } = Array.Empty<int>();

        /// <summary>Fixes lengths and ranges after loading (missing arrays, a shorter ladder in an older save...).</summary>
        public void Normalize(DifficultyLadder ladder)
        {
            UnlockedTier = ladder.Clamp(UnlockedTier);
            SelectedTier = Math.Clamp(SelectedTier, 0, UnlockedTier);
            var scores = new int[ladder.MaxTier + 1];
            if (BestScores != null) Array.Copy(BestScores, scores, Math.Min(BestScores.Length, scores.Length));
            for (int i = 0; i < scores.Length; i++) scores[i] = Math.Max(0, scores[i]);
            BestScores = scores;
        }

        public int Best(int tier) => BestScores != null && tier >= 0 && tier < BestScores.Length ? BestScores[tier] : 0;

        /// <summary>Records a finished run's score at <paramref name="tier"/>. True when it beat that tier's best.</summary>
        public bool RecordScore(int tier, int score)
        {
            if (BestScores == null || tier < 0 || tier >= BestScores.Length || score <= BestScores[tier]) return false;
            BestScores[tier] = score;
            return true;
        }

        /// <summary>Picks <paramref name="tier"/> for the next run if it is unlocked. True when it changed.</summary>
        public bool Select(int tier)
        {
            if (!DifficultyLadder.IsUnlocked(UnlockedTier, tier) || tier == SelectedTier) return false;
            SelectedTier = tier;
            return true;
        }
    }
}
