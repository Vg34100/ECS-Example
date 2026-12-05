using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Data;

namespace ECS_Base.Mechanics.Economy.Systems
{
    /// <summary>
    /// Catalog entries with ranks: entry i at rank r (1-based) applies <c>ranksByEntry[i][r - 1]</c>; rank 0 applies nothing.
    /// Rank r costs <c>basePrice * multipliers[r - 1]</c> (so <c>multipliers.Count</c> is the max rank). The prototype owns
    /// where ranks are stored; this only holds the rules.
    /// </summary>
    public static class RankedModifiers
    {
        /// <summary>A stat after every active entry's current rank, in catalog order (Add/Multiply/Set).</summary>
        public static float Resolve(IReadOnlyList<ModifierDefinition[]> ranksByEntry, int activeMask, Func<int, int> rankOf, string statId, float baseValue)
        {
            float value = baseValue;
            for (int i = 0; i < ranksByEntry.Count; i++)
            {
                if (!ModifierFlags.Has(activeMask, i)) continue;
                var ranks = ranksByEntry[i];
                if (ranks == null || ranks.Length == 0) continue;
                int rank = Math.Min(rankOf(i), ranks.Length);
                if (rank <= 0) continue;
                var effects = ranks[rank - 1].Effects;
                for (int e = 0; e < effects.Length; e++)
                    if (effects[e].StatId == statId) value = effects[e].ApplyTo(value);
            }
            return value;
        }

        /// <summary>Price of rank <paramref name="rank"/> (1-based), or -1 past the last rank.</summary>
        public static int PriceOfRank(int basePrice, int rank, IReadOnlyList<int> multipliers) =>
            rank >= 1 && rank <= multipliers.Count ? basePrice * multipliers[rank - 1] : -1;

        /// <summary>Price of the next rank after <paramref name="currentRank"/>, or -1 when maxed.</summary>
        public static int NextRankPrice(int basePrice, int currentRank, IReadOnlyList<int> multipliers) =>
            PriceOfRank(basePrice, Math.Max(0, currentRank) + 1, multipliers);

        /// <summary>Every rank of one entry.</summary>
        public static int TotalPrice(int basePrice, IReadOnlyList<int> multipliers)
        {
            int total = 0;
            for (int i = 0; i < multipliers.Count; i++) total += basePrice * multipliers[i];
            return total;
        }

        /// <summary>Buys the next rank if affordable and not maxed (spends and raises <paramref name="rank"/>).</summary>
        public static bool TryBuyNextRank(ref int balance, ref int rank, int basePrice, IReadOnlyList<int> multipliers)
        {
            int price = NextRankPrice(basePrice, rank, multipliers);
            return price >= 0 && CurrencyWallet.TryBuyRank(ref balance, ref rank, multipliers.Count, price);
        }
    }
}
