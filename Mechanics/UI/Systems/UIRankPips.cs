using System;

namespace ECS_Base.Mechanics.UI.Systems
{
    public enum UIRankPipState { Empty, Owned, Offered }

    /// <summary>
    /// Rank pips shared by upgrade lists and offer cards: owned ranks are filled, the rank an offer would give is
    /// highlighted (gently pulsing unless Reduced Flashing), the rest are empty. Ranks are never also written as "1/3".
    /// </summary>
    public static class UIRankPips
    {
        /// <summary>State of pip <paramref name="pip"/> (0-based) with <paramref name="rank"/> owned and an offer up to <paramref name="offeredRank"/> (0 = no offer).</summary>
        public static UIRankPipState State(int pip, int rank, int offeredRank)
        {
            if (pip < rank) return UIRankPipState.Owned;
            if (offeredRank > rank && pip < offeredRank) return UIRankPipState.Offered;
            return UIRankPipState.Empty;
        }

        /// <summary>Brightness of an offered pip: a slow 0.6..1 breathe, or a steady 1 with Reduced Flashing.</summary>
        public static float OfferedGlow(float time, bool calm) => calm ? 1f : .8f + .2f * MathF.Sin(time * 3.4f);

        /// <summary>Single-rank rare upgrades read better as a RARE tag than as one lonely pip.</summary>
        public static bool UseRareTag(int maxRank, bool rare) => rare && maxRank <= 1;
    }
}
