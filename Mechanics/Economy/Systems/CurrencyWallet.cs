namespace ECS_Base.Mechanics.Economy.Systems
{
    /// <summary>
    /// Wallet rules on a plain balance field, for prototypes whose save format already owns the number
    /// (e.g. a field on their progression component). <see cref="Components.CurrencyWalletComponent"/> wraps the same rules.
    /// </summary>
    public static class CurrencyWallet
    {
        public static bool CanAfford(int balance, int price) => price >= 0 && balance >= price;

        /// <summary>Spends and returns true, or leaves the balance untouched and returns false.</summary>
        public static bool TrySpend(ref int balance, int price)
        {
            if (!CanAfford(balance, price)) return false;
            balance -= price;
            return true;
        }

        /// <summary>Adds a reward. Negative amounts are ignored (use TrySpend to take currency).</summary>
        public static void Earn(ref int balance, int amount)
        {
            if (amount > 0) balance += amount;
        }

        /// <summary>Buys one rank of a capped upgrade: spends <paramref name="price"/> and raises <paramref name="rank"/> if it is below <paramref name="maxRank"/>.</summary>
        public static bool TryBuyRank(ref int balance, ref int rank, int maxRank, int price)
        {
            if (rank >= maxRank || !TrySpend(ref balance, price)) return false;
            rank++;
            return true;
        }
    }
}
