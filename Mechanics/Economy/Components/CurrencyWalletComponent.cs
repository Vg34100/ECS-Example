using ECS_Base.Mechanics.Economy.Systems;

namespace ECS_Base.Mechanics.Economy.Components
{
    /// <summary>A persistent currency balance (meta currency, skill points...). Spending never goes negative.</summary>
    public struct CurrencyWalletComponent
    {
        public int Balance;

        public CurrencyWalletComponent(int balance) { Balance = balance; }

        public bool CanAfford(int price) => CurrencyWallet.CanAfford(Balance, price);
        /// <summary>Spends <paramref name="price"/> and returns true, or changes nothing and returns false.</summary>
        public bool TrySpend(int price) => CurrencyWallet.TrySpend(ref Balance, price);
        public void Earn(int amount) => CurrencyWallet.Earn(ref Balance, amount);
    }
}
