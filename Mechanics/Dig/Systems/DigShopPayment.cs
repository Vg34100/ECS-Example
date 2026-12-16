using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Who pays for a ware at an in-run counter: carried gold everywhere, except CONTRACT, whose supply rack is paid from
    /// the banked haul (gear sets the quota back by its price; one-time kit is remembered for the chain). The shop UI
    /// calls <see cref="TryPay"/> and <see cref="Balance"/> instead of touching <c>player.Gold</c>.
    /// </summary>
    public static class DigShopPayment
    {
        public static bool TryPay(World world, ref DigPlayerComponent player, DigShopItemComponent item)
        {
            if (DigWorldUtils.TryGetRun(world, out var runEntity, out var run) && run.Contract != null)
            {
                if (!DigContractRules.TryPay(run.Contract, ref run, item.Cost)) return false;
                if (DigContractRules.Ware(item.Type) is { Once: true }) run.Contract.Owned.Add(item.Type);
                world.AddComponent(runEntity, run);
                return true;
            }
            if (player.Gold < item.Cost) return false;
            player.Gold -= item.Cost;
            return true;
        }

        /// <summary>What the player can spend at this counter (carried gold, or CONTRACT's banked haul).</summary>
        public static int Balance(World world, DigPlayerComponent player) =>
            DigWorldUtils.TryGetRun(world, out _, out var run) && run.Contract != null ? run.Contract.Banked : player.Gold;

        /// <summary>The shop panel's currency at this counter (carried gold, or CONTRACT's banked haul).</summary>
        public static DigShopCurrency Currency(World world) =>
            DigWorldUtils.TryGetRun(world, out _, out var run) && run.Contract != null ? DigShopCurrency.Banked : DigShopCurrency.Gold;

        /// <summary>The currency word for prompts ("GOLD", or "BANKED" in CONTRACT).</summary>
        public static string CurrencyWord(World world) =>
            DigWorldUtils.TryGetRun(world, out _, out var run) && run.Contract != null ? "BANKED" : "GOLD";
    }
}
