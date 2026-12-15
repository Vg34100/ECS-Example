using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>What a gem is (decision pending with the user, 2026-12-15): gold worth more, or its own currency.</summary>
    public enum DigGemMode
    {
        /// <summary>gems:gold (default): a gem cell pays gold like the rest; one gold counter, gold-coloured "+N".</summary>
        Gold,
        /// <summary>gems:resource: gems are their own currency, carried and banked apart from gold, spent on chosen upgrades.</summary>
        Resource,
    }

    /// <summary>
    /// The economy pass (2026-12-15) in one place. The user filled the satchel in two TOPSOIL levels (~400 gold and
    /// ~75 iron a level, ~2 min each) and paid 68% of the 1200 debt in 3 shifts; the shop's first ranks cost under one
    /// level of iron. Target pacing (checked against <see cref="DigIncomeModel"/> by DigEconomyTests):
    /// <list type="bullet">
    /// <item>A good level is about 40% of the old one (TOPSOIL ~200 gold, deeper biomes more).</item>
    /// <item>The starting shift satchel holds about two good TOPSOIL levels (one good deep level); ORE SATCHEL ranks are
    /// what let a long shift pay.</item>
    /// <item>The first sentence takes about 15 shifts (12-20) with a milestone every one or two shifts.</item>
    /// <item>A first upgrade rank costs about one shift of iron, a top rank three to four.</item>
    /// </list>
    /// Ore prices stay in <see cref="DigBiomes"/>, upgrade prices in <see cref="DigUpgrades"/>, milestones in
    /// <see cref="DigMilestones"/>; the rest is here.
    /// </summary>
    public static class DigEconomy
    {
        // ---------------- pacing targets (the model must land inside these) ----------------
        /// <summary>A good TOPSOIL level for the calibrated player (gold, iron).</summary>
        public const int TargetTopsoilGoldMin = 150, TargetTopsoilGoldMax = 260;
        public const int TargetTopsoilIronMin = 25, TargetTopsoilIronMax = 65; // iron per level barely changed: the prices went up instead
        /// <summary>Shifts to pay the first sentence (a typical player).</summary>
        public const int TargetShiftsMin = 12, TargetShiftsMax = 20;

        // ---------------- ore density (layout-safe: noise thresholds and draw outcomes, no extra random draws) ----------------
        /// <summary>Noise threshold for the room templates' ore veins (0.62 before; higher = sparser).</summary>
        public const float TemplateOre = 0.70f;
        /// <summary>Share of a HARD SHELL pocket's ring that is gold (0.6 before; the rest is hard rock).</summary>
        public const double ShellRingGold = 0.4;
        /// <summary>Share of a guarded / nest chamber's vein wall that is gold beyond the gem face (0.45 before).</summary>
        public const double ChamberVeinGold = 0.3;

        /// <summary>Gold / iron an ore bar pays on shift level <paramref name="level"/> (0-based). Was 30+6L / 12+2L.</summary>
        public static int BarGold(int level) => 12 + 3 * level;
        public static int BarIron(int level) => 6 + level;

        // ---------------- gems ----------------
        /// <summary>gems:resource: gems one mined gem cell pays.</summary>
        public const int GemsPerCell = 1;

        public static string GemModeId(DigGemMode mode) => mode == DigGemMode.Resource ? "resource" : "gold";

        /// <summary>Default gems:resource (the user's pick, 2026-12-15); only an explicit "gold" keeps gems paying gold.</summary>
        public const DigGemMode DefaultGemMode = DigGemMode.Resource;

        public static DigGemMode ParseGemMode(string id) =>
            string.Equals(id, "gold", StringComparison.OrdinalIgnoreCase) ? DigGemMode.Gold
            : string.Equals(id, "resource", StringComparison.OrdinalIgnoreCase) ? DigGemMode.Resource : DefaultGemMode;

        public static DigGemMode GemModeOf(DigMetaState meta) => ParseGemMode(meta?.GemMode);

        /// <summary>
        /// gems:resource prices: the upgrades that cost gems instead of iron (the grapple and scanner lines: any upgrade
        /// that needs the GRAPPLE or SCANNER license, plus these ids), gems per rank. Other upgrades keep iron.
        /// </summary>
        public static readonly int[] GemCosts = { 40, 90, 160, 240 };
        public static readonly HashSet<string> GemPricedIds = new HashSet<string> { "cable", "grapple", "scanner" };

        public static bool CostsGems(DigUpgrade upgrade, DigGemMode mode) =>
            mode == DigGemMode.Resource && upgrade != null && upgrade.Currency == DigCurrency.Iron
            && (GemPricedIds.Contains(upgrade.Id) || upgrade.License == DigLicense.Grapple || upgrade.License == DigLicense.Scanner);

        /// <summary>The currency the next rank is paid in (gems for the gem-priced lines in gems:resource).</summary>
        public static DigCurrency CurrencyOf(DigUpgrade upgrade, DigGemMode mode) => CostsGems(upgrade, mode) ? DigCurrency.Gem : upgrade.Currency;

        /// <summary>Price of rank <paramref name="rank"/> (0-based) in <see cref="CurrencyOf"/>.</summary>
        public static int CostOf(DigUpgrade upgrade, int rank, DigGemMode mode)
        {
            if (upgrade == null || rank < 0 || rank >= upgrade.MaxRank) return -1;
            return CostsGems(upgrade, mode) ? GemCosts[Math.Min(rank, GemCosts.Length - 1)] : upgrade.Costs[rank];
        }

        public static int Balance(DigMetaState meta, DigCurrency currency) => meta == null ? 0 : currency switch
        {
            DigCurrency.Iron => meta.Iron,
            DigCurrency.Relic => meta.Relics,
            DigCurrency.Gem => meta.Gems,
            _ => 0,
        };

        public static void Spend(DigMetaState meta, DigCurrency currency, int amount)
        {
            switch (currency)
            {
                case DigCurrency.Iron: meta.Iron -= amount; break;
                case DigCurrency.Relic: meta.Relics -= amount; break;
                case DigCurrency.Gem: meta.Gems -= amount; break;
            }
        }

        public static string CurrencyName(DigCurrency currency) => currency switch
        {
            DigCurrency.Iron => "IRON",
            DigCurrency.Relic => "RELIC",
            DigCurrency.Gem => "GEMS",
            _ => string.Empty,
        };

        /// <summary>
        /// Splits a pickaxe bite's value by the player's gem mode: in gems:gold the gem cells' gold goes into the satchel
        /// with the rest; in gems:resource it does not, and the gem cells become carried gems instead.
        /// Returns the gold that fit in the satchel; <paramref name="gems"/> = gems picked up.
        /// </summary>
        public static int Collect(ref Components.DigPlayerComponent player, int gold, int gemGold, int gemCells, out int gems)
        {
            gems = 0;
            if (player.GemsAsResource)
            {
                gold = Math.Max(0, gold - gemGold);
                gems = gemCells * GemsPerCell;
                player.Gems += gems;
            }
            return DigRunRules.CollectGold(ref player, gold);
        }

        // ---------------- save migration (version 2 -> 3) ----------------
        /// <summary>The 2026-12-15 first-sentence debt before this pass.</summary>
        public const int OldFirstSentenceDebt = 1200;
        /// <summary>Migration cap: debt a migrated save is credited per shift it worked (a typical early shift now).</summary>
        public const int MigratedGoldPerShift = 800;

        /// <summary>
        /// Version 2 -> 3: debt paid at the old (too fast) rates. The save keeps its share of the debt, but never more
        /// than <see cref="MigratedGoldPerShift"/> per shift it has worked (so 68% after 3 shifts becomes 3 shifts' worth).
        /// The debt total scales to the new size (NG+ sentences too). A served sentence stays served. Licenses, standing,
        /// tunneller routes, fired milestones, iron, relics and upgrade ranks are kept as they are; milestones the new
        /// share reaches fire silently. True if the save changed.
        /// </summary>
        public static bool MigrateEconomy(DigMetaState meta)
        {
            if (meta == null || meta.Version >= 3) return false;
            int oldTotal = Math.Max(1, meta.DebtTotal);
            double share = Math.Clamp(meta.DebtPaid / (double)oldTotal, 0.0, 1.0);
            double scale = DigMetaState.FirstSentenceDebt / (double)OldFirstSentenceDebt;
            int newTotal = Math.Max(DigMetaState.FirstSentenceDebt, (int)(Math.Round(oldTotal * scale / 50.0) * 50.0));
            int paid;
            if (meta.SentenceServed || meta.DebtPaid >= oldTotal) paid = newTotal;
            else
            {
                long cap = (long)Math.Max(0, meta.Runs) * MigratedGoldPerShift;
                paid = (int)Math.Min(Math.Round(share * newTotal), Math.Min(cap, newTotal - 1));
            }
            meta.DebtTotal = newTotal;
            meta.DebtPaid = Math.Max(0, paid);
            meta.TunnelGold = Math.Max(0, meta.TunnelGold); // partial tunneller payments are in gold already: kept
            meta.GemMode ??= GemModeId(DefaultGemMode);
            meta.Version = 3;
            DigMilestones.Check(meta, queueCards: false);
            return true;
        }
    }
}
