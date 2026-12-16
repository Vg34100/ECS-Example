using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.Progression.Data
{
    /// <summary>Spending <see cref="OfferTokensComponent"/> tokens and reading the banned offers.</summary>
    public static class OfferTokens
    {
        public const int MaxOfferId = 63;

        public static bool IsBanned(in OfferTokensComponent tokens, int offerId) =>
            offerId >= 0 && offerId <= MaxOfferId && (tokens.BannedMask & (1UL << offerId)) != 0;

        /// <summary>Spends a reroll. False when none is left (nothing changes).</summary>
        public static bool TryReroll(ref OfferTokensComponent tokens)
        {
            if (tokens.Rerolls <= 0) return false;
            tokens.Rerolls--;
            return true;
        }

        /// <summary>Spends a banish on <paramref name="offerId"/>. False when none is left, the id is out of range or already banned.</summary>
        public static bool TryBanish(ref OfferTokensComponent tokens, int offerId)
        {
            if (tokens.Banishes <= 0 || offerId < 0 || offerId > MaxOfferId || IsBanned(tokens, offerId)) return false;
            tokens.Banishes--;
            tokens.BannedMask |= 1UL << offerId;
            return true;
        }
    }
}
