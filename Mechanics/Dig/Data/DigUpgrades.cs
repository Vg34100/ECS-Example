using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigCurrency { Iron, Relic, Gem }

    /// <summary>One permanent hub upgrade: a cost per rank and what each rank adds to the run loadout.</summary>
    public sealed class DigUpgrade
    {
        public string Id { get; init; }
        public string Name { get; init; }
        public string Description { get; init; }
        public DigCurrency Currency { get; init; } = DigCurrency.Iron;
        /// <summary>Cost of rank 1, 2, ... (length = max rank).</summary>
        public int[] Costs { get; init; }
        public Action<DigLoadout, int> Apply { get; init; }
        /// <summary>The tool license this upgrade needs before it can be bought (None = always).</summary>
        public DigLicense License { get; init; } = DigLicense.None;
        public int MaxRank => Costs.Length;
    }

    /// <summary>The player's starting kit for a run, built from the hub upgrade ranks.</summary>
    public sealed class DigLoadout
    {
        public float MaxHealth = 5f;
        public int MiningRadius = 5;
        public float SwingInterval = 0.18f;
        public float DrillInterval = 0.05f;
        public int DrillRadius = 3;
        public bool DrillCutsStone;
        public float LanternRadius = 46f;
        /// <summary>GRAPPLE CABLE rank: picks the row of <see cref="DigToolTuning.Grapple"/>.</summary>
        public int GrappleRank;
        /// <summary>SCANNER rank: picks the row of <see cref="DigToolTuning.Scanner"/>.</summary>
        public int ScannerRank;
        public int CarryCap = 150;
        /// <summary>CHARGE RACK rank: picks the row of <see cref="DigToolTuning.Bombs"/>.</summary>
        public int BombRank;
        public float RelayRate = 0.75f;
        /// <summary>Extra drill fuel tank (FUEL TANK upgrade), added to <see cref="DigShiftRules.FuelTank"/> in a shift.</summary>
        public float FuelTankBonus;
        public bool SecondWind;
    }

    /// <summary>
    /// Hub upgrade table (prison workshop, paid in iron; SECOND WIND in relics). Prices: economy pass 2026-12-15
    /// (DigEconomy: a first rank ~ one shift of iron, a top rank three to four; gems:resource re-prices the grapple and
    /// scanner lines in gems, DigEconomy.GemCosts). Ranks live in the meta save by
    /// <see cref="DigUpgrade.Id"/>: never rename an Id.
    /// </summary>
    public static class DigUpgrades
    {
        public const string FuelTankId = "fueltank";
        /// <summary>RELAY LINK's id (removed 2026-12-13: shifts have no relays). Old saves map its ranks to FUEL TANK.</summary>
        public const string RetiredRelayLinkId = "relay";
        public const float FuelPerRank = 40f;

        public static readonly IReadOnlyList<DigUpgrade> All = new List<DigUpgrade>
        {
            new DigUpgrade { Id = "pick", Name = "PICK HEAD", Description = "Bigger, faster pickaxe bites", Costs = new[] { 120, 300, 650 },
                Apply = (l, r) => { l.MiningRadius += r; l.SwingInterval -= 0.025f * r; } },
            new DigUpgrade { Id = "drill", Name = "DRILL BIT", Description = "Faster drill. Rank 2: cuts stone", License = DigLicense.Drill, Costs = new[] { 150, 350, 700 },
                Apply = (l, r) => { l.DrillInterval -= 0.007f * r; l.DrillCutsStone = r >= 2; if (r >= 3) l.DrillRadius += 1; } },
            new DigUpgrade { Id = "hull", Name = "HULL PLATING", Description = "+1 max health per rank", Costs = new[] { 100, 220, 420, 750 },
                Apply = (l, r) => l.MaxHealth += r },
            new DigUpgrade { Id = "lantern", Name = "LANTERN", Description = "Wider light in the dark", Costs = new[] { 80, 200, 450 },
                Apply = (l, r) => l.LanternRadius += 16f * r },
            new DigUpgrade { Id = "cable", Name = "GRAPPLE CABLE", Description = "Rank 1: longer line. 2: faster reel. 3: stronger swing. 4: all three", License = DigLicense.Grapple, Costs = new[] { 100, 220, 420, 700 },
                Apply = (l, r) => l.GrappleRank = r },
            new DigUpgrade { Id = "satchel", Name = "ORE SATCHEL", Description = "Satchel holds +600 gold a shift per rank", Costs = new[] { 150, 350, 700 },
                Apply = (l, r) => l.CarryCap += 100 * r },
            new DigUpgrade { Id = "bombs", Name = "CHARGE RACK", Description = "+2 bombs per run and a bigger blast per rank", License = DigLicense.Bombs, Costs = new[] { 120, 280, 550 },
                Apply = (l, r) => l.BombRank = r },
            new DigUpgrade { Id = FuelTankId, Name = "FUEL TANK", Description = $"+{(int)FuelPerRank} drill fuel per rank", License = DigLicense.Drill, Costs = new[] { 150, 320, 600 },
                Apply = (l, r) => l.FuelTankBonus += FuelPerRank * r },
            new DigUpgrade { Id = "scanner", Name = "SCANNER", Description = "Rank 1: wider ping. 2: longer ping. 3: compass to the lift and relic", License = DigLicense.Scanner, Costs = new[] { 150, 320, 650 },
                Apply = (l, r) => l.ScannerRank = r },
            new DigUpgrade { Id = "secondwind", Name = "SECOND WIND", Description = "Once per run, survive a lethal hit", Currency = DigCurrency.Relic, Costs = new[] { 1 },
                Apply = (l, r) => l.SecondWind = r > 0 },
        };

        /// <summary>Save migration: owned RELAY LINK ranks become FUEL TANK ranks one for one (its first two ranks cost
        /// the same iron, 40 and 90), on top of any FUEL TANK ranks already owned, capped at FUEL TANK's max; the iron
        /// of ranks over the cap is refunded. True if the save changed.</summary>
        public static bool MigrateRetiredUpgrades(DigMetaState meta)
        {
            if (meta?.Ranks == null || !meta.Ranks.TryGetValue(RetiredRelayLinkId, out int relay)) return false;
            meta.Ranks.Remove(RetiredRelayLinkId);
            if (relay <= 0) return true;
            var tank = Get(FuelTankId);
            int owned = meta.RankOf(FuelTankId);
            int target = Math.Min(tank.MaxRank, owned + relay);
            meta.Ranks[FuelTankId] = target;
            int[] relayCosts = { 40, 90 };
            for (int r = target - owned; r < relay; r++) meta.Iron += r < relayCosts.Length ? relayCosts[r] : relayCosts[^1];
            return true;
        }

        public static DigUpgrade Get(string id)
        {
            foreach (var u in All) if (u.Id == id) return u;
            return null;
        }

        public static DigLoadout BuildLoadout(DigMetaState meta)
        {
            var loadout = new DigLoadout();
            if (meta == null) return loadout;
            foreach (var upgrade in All)
            {
                int rank = meta.RankOf(upgrade.Id);
                if (rank > 0) upgrade.Apply(loadout, Math.Min(rank, upgrade.MaxRank));
            }
            return loadout;
        }
    }
}
