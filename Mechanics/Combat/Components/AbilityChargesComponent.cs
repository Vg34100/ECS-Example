using ECS_Base.Mechanics.Combat.Data;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Extra uses of an entity's ability on top of its own cooldown (see <see cref="ChargeBank"/>). The prototype's ability
    /// code spends them with <see cref="ChargeBank.TryConsume"/>. <see cref="BonusKey"/>: the value (e.g. a wave number)
    /// the bonus charge belongs to; when the prototype reports a new key the bonus is lost.
    /// </summary>
    public struct AbilityChargesComponent
    {
        public ChargeBank Bank;
        public int BonusKey;

        public AbilityChargesComponent(ChargeBank bank) { Bank = bank; BonusKey = int.MinValue; }

        /// <summary>The bonus charge lasts while <paramref name="key"/> stays the same (e.g. the current wave).</summary>
        public static void KeepBonusFor(ref AbilityChargesComponent charges, int key)
        {
            if (charges.BonusKey != int.MinValue && charges.BonusKey != key) charges.Bank.LoseBonus();
            charges.BonusKey = key;
        }
    }
}
