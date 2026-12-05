using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Economy.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Stat ids the Arcade meta modules modify. Base values live where the stat is applied.</summary>
    public static class ArenaMetaStats
    {
        public const string FireRateLevel = "fire-rate-level";
        public const string MaxHealth = "max-health";
        public const string AbilityInterval = "ability-interval";
        public const string SecondaryInterval = "secondary-interval";
        public const string DashCooldown = "dash-cooldown";
        public const string MoveSpeed = "move-speed";
        public const string MagnetRange = "pickup-magnet-range";
        public const string ScoreMultiplier = "score-multiplier";
    }

    /// <summary>One Arcade meta module: rank r (1-based) applies <see cref="Ranks"/>[r - 1]; rank r costs Price x RankPriceMultipliers[r - 1].</summary>
    public sealed record ArenaMetaModule(ArenaMetaUpgrade Kind, string Name, string Description, int Price, UIPreviewShape Shape, Color Color, ModifierDefinition[] Ranks)
    {
        /// <summary>Rank 1 (the original unlock).</summary>
        public ModifierDefinition Modifier => Ranks[0];
    }

    /// <summary>
    /// The Arcade meta modules (home > META SHOP / META INVENTORY): price, text, look and effect of each rank.
    /// Index i is <see cref="ArenaMetaUpgrade"/> value i and bit i of the saved Unlocked/EquippedMetaMask. Ranks live in
    /// vector_arcade.json (<see cref="ArenaArcadeProgress"/>); owning a module means at least rank 1.
    /// </summary>
    public static class ArenaMetaModules
    {
        public const int MaxRank = 3;
        /// <summary>Rank 1 costs the base price, rank 2 five times it, rank 3 twelve times it.</summary>
        public static readonly int[] RankPriceMultipliers = { 1, 5, 12 };

        private static ModifierDefinition[] Ranked(string id, Func<float, StatModifier> effect, params float[] values)
        {
            var ranks = new ModifierDefinition[values.Length];
            for (int i = 0; i < values.Length; i++) ranks[i] = new ModifierDefinition(i == 0 ? id : $"{id}-{i + 1}", effect(values[i]));
            return ranks;
        }

        public static readonly ArenaMetaModule[] All =
        {
            new(ArenaMetaUpgrade.FireCircuit, "FIRE CIRCUIT", "Faster primary weapon cadence.", 8, UIPreviewShape.Circle, new Color(245, 239, 184),
                Ranked("fire-circuit", v => StatModifier.Add(ArenaMetaStats.FireRateLevel, v), 1f, 2f, 3f)),
            new(ArenaMetaUpgrade.HullPlating, "HULL PLATING", "Increase maximum hull integrity.", 12, UIPreviewShape.Octagon, new Color(201, 128, 132),
                Ranked("hull-plating", v => StatModifier.Add(ArenaMetaStats.MaxHealth, v), 2f, 4f, 6f)),
            new(ArenaMetaUpgrade.BombCell, "BOMB CELL", "Improve bomb recharge and blast output.", 16, UIPreviewShape.Hexagon, new Color(255, 163, 92),
                Ranked("bomb-cell", v => StatModifier.Add(ArenaMetaStats.AbilityInterval, v), -2f, -3f, -4f)),
            new(ArenaMetaUpgrade.RayCapacitor, "RAY CAPACITOR", "Shorten secondary weapon recovery.", 20, UIPreviewShape.Diamond, new Color(183, 219, 255),
                Ranked("ray-capacitor", v => StatModifier.Set(ArenaMetaStats.SecondaryInterval, v), .85f, .7f, .55f)),
            new(ArenaMetaUpgrade.DashCore, "DASH CORE", "Shorten dash recovery time.", 24, UIPreviewShape.Triangle, new Color(157, 226, 213),
                Ranked("dash-core", v => StatModifier.Set(ArenaMetaStats.DashCooldown, v), .42f, .34f, .26f)),
            new(ArenaMetaUpgrade.KineticDrive, "KINETIC DRIVE", "Increase base movement speed.", 28, UIPreviewShape.Plus, new Color(124, 228, 240),
                Ranked("kinetic-drive", v => StatModifier.Add(ArenaMetaStats.MoveSpeed, v), 30f, 45f, 60f)),
            new(ArenaMetaUpgrade.MagnetLens, "MAGNET LENS", "Increase XP pickup magnet range.", 32, UIPreviewShape.Pentagon, new Color(178, 121, 235),
                Ranked("magnet-lens", v => StatModifier.Set(ArenaMetaStats.MagnetRange, v), 145f, 190f, 240f)),
            new(ArenaMetaUpgrade.ScoreRelay, "SCORE RELAY", "Increase score earned from every run.", 36, UIPreviewShape.RoundedSquare, new Color(255, 215, 115),
                Ranked("score-relay", v => StatModifier.Multiply(ArenaMetaStats.ScoreMultiplier, v), 1.2f, 1.35f, 1.5f)),
        };

        public static int Count => All.Length;

        private static readonly ModifierDefinition[][] RankTable = Array.ConvertAll(All, module => module.Ranks);

        /// <summary>A module's rank: the saved rank, at least 1 once it is owned (or equipped), 0 otherwise.</summary>
        public static int Rank(in ArenaMetaProgressionComponent meta, int[] ranks, int index)
        {
            if (index < 0 || index >= All.Length) return 0;
            bool held = ModifierFlags.Has(meta.UnlockedMetaMask, index) || ModifierFlags.Has(meta.EquippedMetaMask, index);
            if (!held) return 0;
            int saved = ranks != null && index < ranks.Length ? ranks[index] : 0;
            return Math.Clamp(saved, 1, MaxRank);
        }

        /// <summary>Rank from the live Arcade progress.</summary>
        public static int Rank(in ArenaMetaProgressionComponent meta, int index) => Rank(meta, ArenaArcadeProgress.Data.ModuleRanks, index);

        /// <summary>A stat after the equipped modules at their ranks: <paramref name="baseValue"/> is the unmodified value.</summary>
        public static float Resolve(in ArenaMetaProgressionComponent meta, int[] ranks, string statId, float baseValue)
        {
            var copy = meta;
            return RankedModifiers.Resolve(RankTable, meta.EquippedMetaMask, index => Rank(copy, ranks, index), statId, baseValue);
        }

        /// <summary>A stat after the equipped modules, with ranks from the live Arcade progress.</summary>
        public static float Resolve(in ArenaMetaProgressionComponent meta, string statId, float baseValue) =>
            Resolve(meta, ArenaArcadeProgress.Data.ModuleRanks, statId, baseValue);

        public static bool IsOwned(in ArenaMetaProgressionComponent meta, int index) => ModifierFlags.Has(meta.UnlockedMetaMask, index);
        public static bool IsEquipped(in ArenaMetaProgressionComponent meta, int index) => ModifierFlags.Has(meta.EquippedMetaMask, index);

        public static int PriceOfRank(int index, int rank) => RankedModifiers.PriceOfRank(All[index].Price, rank, RankPriceMultipliers);

        /// <summary>CORE for the next rank of a module, or -1 when it is at max rank.</summary>
        public static int NextPrice(in ArenaMetaProgressionComponent meta, int[] ranks, int index) =>
            index < 0 || index >= All.Length ? -1 : RankedModifiers.NextRankPrice(All[index].Price, IsOwned(meta, index) ? Rank(meta, ranks, index) : 0, RankPriceMultipliers);

        /// <summary>CORE for every rank of every module.</summary>
        public static int TotalPrice()
        {
            int total = 0;
            foreach (var module in All) total += RankedModifiers.TotalPrice(module.Price, RankPriceMultipliers);
            return total;
        }

        /// <summary>Shop: unlocks a locked module (rank 1) if CORE covers its price. Buying does not equip.</summary>
        public static bool TryBuy(ref ArenaMetaProgressionComponent meta, int index) =>
            index >= 0 && index < All.Length && ModifierFlags.TryPurchase(ref meta.UnlockedMetaMask, ref meta.Currency, index, All[index].Price);

        /// <summary>
        /// Shop: buys the next rank. A locked module is unlocked at rank 1 (same as <see cref="TryBuy"/>); an owned one goes
        /// up a rank (saved in <paramref name="ranks"/>). False when maxed or CORE is short; nothing changes then.
        /// </summary>
        public static bool TryBuyNextRank(ref ArenaMetaProgressionComponent meta, int[] ranks, int index)
        {
            if (index < 0 || index >= All.Length || ranks == null || index >= ranks.Length) return false;
            if (!IsOwned(meta, index))
            {
                if (!TryBuy(ref meta, index)) return false;
                ranks[index] = 1;
                return true;
            }
            int rank = Rank(meta, ranks, index);
            if (!RankedModifiers.TryBuyNextRank(ref meta.Currency, ref rank, All[index].Price, RankPriceMultipliers)) return false;
            ranks[index] = rank;
            return true;
        }

        /// <summary>Inventory: equips/unequips an owned module.</summary>
        public static bool ToggleEquipped(ref ArenaMetaProgressionComponent meta, int index) =>
            ModifierFlags.TryToggleEquipped(meta.UnlockedMetaMask, ref meta.EquippedMetaMask, index);
    }
}
