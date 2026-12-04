namespace ECS_Base.Mechanics.Economy.Systems
{
    /// <summary>Owned/equipped flags by catalog index, stored in an int mask (up to 32 entries).</summary>
    public static class ModifierFlags
    {
        public const int MaxEntries = 32;

        public static bool Has(int mask, int index) => index >= 0 && index < MaxEntries && (mask & (1 << index)) != 0;

        public static void Set(ref int mask, int index)
        {
            if (index >= 0 && index < MaxEntries) mask |= 1 << index;
        }

        /// <summary>Equips or unequips an owned entry. Locked entries are left alone (returns false).</summary>
        public static bool TryToggleEquipped(int unlockedMask, ref int equippedMask, int index)
        {
            if (!Has(unlockedMask, index)) return false;
            equippedMask ^= 1 << index;
            return true;
        }

        /// <summary>Unlocks a locked entry if the balance covers <paramref name="price"/>. Owned entries cost nothing and return false.</summary>
        public static bool TryPurchase(ref int unlockedMask, ref int balance, int index, int price)
        {
            if (index < 0 || index >= MaxEntries || Has(unlockedMask, index)) return false;
            if (!CurrencyWallet.TrySpend(ref balance, price)) return false;
            Set(ref unlockedMask, index);
            return true;
        }
    }
}
