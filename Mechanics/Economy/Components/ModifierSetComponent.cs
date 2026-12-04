using ECS_Base.Mechanics.Economy.Systems;

namespace ECS_Base.Mechanics.Economy.Components
{
    /// <summary>
    /// Which modifiers of a prototype catalog are owned and which are equipped, addressed by catalog index.
    /// The masks are only the storage (so a prototype can keep its save format); use the methods, not bit math.
    /// </summary>
    public struct ModifierSetComponent
    {
        public int UnlockedMask;
        public int EquippedMask;

        public ModifierSetComponent(int unlockedMask = 0, int equippedMask = 0) { UnlockedMask = unlockedMask; EquippedMask = equippedMask; }

        public bool IsUnlocked(int index) => ModifierFlags.Has(UnlockedMask, index);
        public bool IsEquipped(int index) => ModifierFlags.Has(EquippedMask, index);
        public void Unlock(int index) => ModifierFlags.Set(ref UnlockedMask, index);
        /// <summary>Equips or unequips an owned modifier. Locked ones are left alone (returns false).</summary>
        public bool TryToggleEquipped(int index) => ModifierFlags.TryToggleEquipped(UnlockedMask, ref EquippedMask, index);
        /// <summary>Unlocks a locked modifier if the wallet can pay. Buying does not equip.</summary>
        public bool TryPurchase(int index, int price, ref CurrencyWalletComponent wallet) => ModifierFlags.TryPurchase(ref UnlockedMask, ref wallet.Balance, index, price);
    }
}
