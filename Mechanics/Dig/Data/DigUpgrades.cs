using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigCurrency { Iron, Relic }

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
        public float GrappleRange = 110f; // Main caves can be taller than the old 84 px
        public int CarryCap = 150;
        public int Bombs = 2;
        public int BombRadius = 11;
        public float RelayRate = 0.75f;
        public bool SecondWind;
    }

    /// <summary>
    /// Hub upgrade table (prison workshop, paid in iron; SECOND WIND in relics). Ranks live in the meta save by
    /// <see cref="DigUpgrade.Id"/>: never rename an Id.
    /// </summary>
    public static class DigUpgrades
    {
        public static readonly IReadOnlyList<DigUpgrade> All = new List<DigUpgrade>
        {
            new DigUpgrade { Id = "pick", Name = "PICK HEAD", Description = "Bigger, faster pickaxe bites", Costs = new[] { 25, 60, 110 },
                Apply = (l, r) => { l.MiningRadius += r; l.SwingInterval -= 0.025f * r; } },
            new DigUpgrade { Id = "drill", Name = "DRILL BIT", Description = "Faster drill. Rank 2: cuts stone", Costs = new[] { 30, 70, 120 },
                Apply = (l, r) => { l.DrillInterval -= 0.007f * r; l.DrillCutsStone = r >= 2; if (r >= 3) l.DrillRadius += 1; } },
            new DigUpgrade { Id = "hull", Name = "HULL PLATING", Description = "+1 max health per rank", Costs = new[] { 20, 45, 80, 130 },
                Apply = (l, r) => l.MaxHealth += r },
            new DigUpgrade { Id = "lantern", Name = "LANTERN", Description = "Wider light in the dark", Costs = new[] { 15, 35, 70 },
                Apply = (l, r) => l.LanternRadius += 16f * r },
            new DigUpgrade { Id = "cable", Name = "GRAPPLE CABLE", Description = "Longer grapple line", Costs = new[] { 20, 45, 90 },
                Apply = (l, r) => l.GrappleRange += 28f * r },
            new DigUpgrade { Id = "satchel", Name = "ORE SATCHEL", Description = "Carry +100 gold per rank", Costs = new[] { 25, 60, 110 },
                Apply = (l, r) => l.CarryCap += 100 * r },
            new DigUpgrade { Id = "bombs", Name = "CHARGE RACK", Description = "+2 bombs per run, bigger blast", Costs = new[] { 20, 50, 90 },
                Apply = (l, r) => { l.Bombs += 2 * r; l.BombRadius += 2 * r; } },
            new DigUpgrade { Id = "relay", Name = "RELAY LINK", Description = "Relays bank 85% / 95%", Costs = new[] { 40, 90 },
                Apply = (l, r) => l.RelayRate += 0.10f * r },
            new DigUpgrade { Id = "secondwind", Name = "SECOND WIND", Description = "Once per run, survive a lethal hit", Currency = DigCurrency.Relic, Costs = new[] { 1 },
                Apply = (l, r) => l.SecondWind = r > 0 },
        };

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
