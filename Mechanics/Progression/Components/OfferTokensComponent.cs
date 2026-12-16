namespace ECS_Base.Mechanics.Progression.Components
{
    /// <summary>
    /// A run's tokens for its upgrade offers: rerolls (draw the offers again) and banishes (take one offer out of the run's
    /// pool for good), with what is banned so far as a bit mask of offer ids (0-63). Rules in <see cref="Data.OfferTokens"/>.
    /// </summary>
    public struct OfferTokensComponent
    {
        public int Rerolls, RerollsMax;
        public int Banishes, BanishesMax;
        public ulong BannedMask;

        public OfferTokensComponent(int rerolls, int banishes)
        {
            Rerolls = RerollsMax = rerolls < 0 ? 0 : rerolls;
            Banishes = BanishesMax = banishes < 0 ? 0 : banishes;
            BannedMask = 0UL;
        }
    }
}
