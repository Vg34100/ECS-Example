using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One in-run ware (sold at shop nooks, stations, DIVE and CONTRACT shops for carried gold).</summary>
    public sealed class DigWare
    {
        public DigShopItemType Type { get; init; }
        public string Name { get; init; }
        /// <summary>What it does, one plain line (the shop's detail pane).</summary>
        public string Line { get; init; }
        /// <summary>Price in carried gold.</summary>
        public int Cost { get; init; }
        /// <summary>Colour of the ware's world marker.</summary>
        public Color Color { get; init; }
    }

    /// <summary>
    /// The in-run ware table: name, line, price and marker colour per <see cref="DigShopItemType"/>. Every shop that
    /// sells wares reads it (spawning, the shop panel, the HUD context line), so a new ware or a new price is one row
    /// here plus its effect in <c>DigShopSystem.ApplyItem</c>.
    /// </summary>
    public static class DigWares
    {
        public static readonly IReadOnlyList<DigWare> All = new[]
        {
            new DigWare { Type = DigShopItemType.DrillMod, Name = "DRILL MOD", Line = "Drill cuts faster and wider", Cost = 30, Color = new Color(100, 180, 255) },
            new DigWare { Type = DigShopItemType.BombPack, Name = "BOMB PACK", Line = "+3 bombs", Cost = 18, Color = new Color(255, 140, 80) },
            new DigWare { Type = DigShopItemType.ReinforcedSuit, Name = "REINFORCED SUIT", Line = "+1 max health for this run", Cost = 26, Color = new Color(160, 220, 120) },
            new DigWare { Type = DigShopItemType.PatchKit, Name = "PATCH KIT", Line = "Heal 2 health", Cost = 15, Color = new Color(255, 110, 120) },
            new DigWare { Type = DigShopItemType.LanternOil, Name = "LANTERN OIL", Line = "Wider lantern light", Cost = 14, Color = new Color(255, 236, 140) },
            new DigWare { Type = DigShopItemType.SatchelStrap, Name = "SATCHEL STRAP", Line = "Carry 80 more gold", Cost = 20, Color = new Color(200, 160, 110) },
            new DigWare { Type = DigShopItemType.FuelCanister, Name = "FUEL CANISTER", Line = $"+{(int)DigShiftRules.ShopCanisterFuel} drill fuel", Cost = DigShiftRules.ShopCanisterCost, Color = new Color(120, 230, 255) },
        };

        public static DigWare Get(DigShopItemType type)
        {
            foreach (var w in All) if (w.Type == type) return w;
            return new DigWare { Type = type, Name = type.ToString().ToUpperInvariant(), Line = string.Empty, Cost = 20, Color = Color.White };
        }

        public static string Name(DigShopItemType type) => Get(type).Name;
        public static int Cost(DigShopItemType type) => Get(type).Cost;
    }
}
