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
        // 2026-12-16 meta upgrades. Base value 0 (or 1 for the distance multiplier) = off.
        /// <summary>Extra ability charges, each recharging on its own.</summary>
        public const string AbilityCharges = "ability-charges";
        /// <summary>Dash distance multiplier.</summary>
        public const string DashDistance = "dash-distance";
        /// <summary>Extra stored dashes.</summary>
        public const string DashCharges = "dash-charges";
        /// <summary>1 = a fire press ends the dash.</summary>
        public const string DashCancel = "dash-cancel";
        /// <summary>Seconds between "hit restores the dash" (0 = off).</summary>
        public const string EmergencyDashCooldown = "emergency-dash-cooldown";
        /// <summary>Seconds fully charged before a bonus ability charge builds (0 = off).</summary>
        public const string AbilityOverflowSeconds = "ability-overflow-seconds";
        /// <summary>Random rank-1 round upgrades at the start of a run.</summary>
        public const string QuickStartUpgrades = "quick-start-upgrades";
        /// <summary>Level-up rerolls per run.</summary>
        public const string Rerolls = "rerolls";
        /// <summary>Level-up banishes per run.</summary>
        public const string Banishes = "banishes";
    }

    /// <summary>
    /// One Arcade meta module: rank r (1-based) applies <see cref="Ranks"/>[r - 1]; rank r costs Price x RankPriceMultipliers[r - 1].
    /// <see cref="MaxRank"/> = Ranks.Length (1 for the rule modules that have nothing to grow, 3 for the rest).
    /// <see cref="RankLines"/>: what each rank gives, as the shop shows it.
    /// </summary>
    public sealed record ArenaMetaModule(ArenaMetaUpgrade Kind, string Name, string Description, int Price, UIPreviewShape Shape, Color Color, ModifierDefinition[] Ranks,
        string[] RankLines = null)
    {
        /// <summary>Rank 1 (the original unlock).</summary>
        public ModifierDefinition Modifier => Ranks[0];
        public int MaxRank => Ranks.Length;
    }

    /// <summary>
    /// The Arcade meta modules (home > META SHOP / META INVENTORY): price, text, look and effect of each rank.
    /// Index i is <see cref="ArenaMetaUpgrade"/> value i and bit i of the saved Unlocked/EquippedMetaMask. Ranks live in
    /// vector_arcade.json (<see cref="ArenaArcadeProgress"/>); owning a module means at least rank 1.
    /// </summary>
    public static class ArenaMetaModules
    {
        /// <summary>The highest rank any module has (rule modules stop at 1, see <see cref="MaxRankOf"/>).</summary>
        public const int MaxRank = 3;
        /// <summary>Rank 1 costs the base price, rank 2 five times it, rank 3 twelve times it.</summary>
        public static readonly int[] RankPriceMultipliers = { 1, 5, 12 };

        /// <summary>Ranks module <paramref name="index"/> has (1-3; 0 for an unknown index).</summary>
        public static int MaxRankOf(int index) => index < 0 || index >= All.Length ? 0 : Math.Min(MaxRank, All[index].MaxRank);

        /// <summary>The price multipliers of one module's ranks (the first <see cref="MaxRankOf"/> of <see cref="RankPriceMultipliers"/>).</summary>
        private static int[] MultipliersOf(int index) => RankPriceMultipliers[..MaxRankOf(index)];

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
            // 2026-12-16 meta upgrades (first-pass prices; Arcade only, never Story or DAILY).
            new(ArenaMetaUpgrade.SecondCharge, "SECOND CHARGE", "Your ability holds two charges that recharge separately.", 60, UIPreviewShape.TripleDot, new Color(206, 150, 255),
                Ranked("second-charge", v => StatModifier.Add(ArenaMetaStats.AbilityCharges, v), 1f), new[] { "2 ability charges" }),
            new(ArenaMetaUpgrade.LongDash, "LONG DASH", "Your dash travels farther.", 30, UIPreviewShape.Chevron, new Color(120, 236, 214),
                Ranked("long-dash", v => StatModifier.Set(ArenaMetaStats.DashDistance, v), 1.35f, 1.7f, 2f), new[] { "Dash distance x1.35", "Dash distance x1.7", "Dash distance x2" }),
            new(ArenaMetaUpgrade.DashCharge, "DASH CHARGE", "Store a second dash. Each recharges separately.", 50, UIPreviewShape.Capsule, new Color(150, 240, 200),
                Ranked("dash-charge", v => StatModifier.Add(ArenaMetaStats.DashCharges, v), 1f), new[] { "2 dashes" }),
            new(ArenaMetaUpgrade.DashCancel, "DASH CANCEL", "Pressing fire during a dash ends it at once.", 20, UIPreviewShape.Slash, new Color(255, 196, 120),
                Ranked("dash-cancel", v => StatModifier.Set(ArenaMetaStats.DashCancel, v), 1f), new[] { "Fire ends the dash" }),
            new(ArenaMetaUpgrade.EmergencyDash, "EMERGENCY DASH", "Taking damage gives your dash back. Has its own cooldown.", 40, UIPreviewShape.Burst, new Color(255, 128, 128),
                Ranked("emergency-dash", v => StatModifier.Set(ArenaMetaStats.EmergencyDashCooldown, v), 12f, 9f, 6f), new[] { "Once every 12 s", "Once every 9 s", "Once every 6 s" }),
            new(ArenaMetaUpgrade.AbilityOverflow, "ABILITY OVERFLOW", "Keep your ability full long enough to build a bonus charge. Lost between waves.", 45, UIPreviewShape.Bullseye, new Color(236, 170, 255),
                Ranked("ability-overflow", v => StatModifier.Set(ArenaMetaStats.AbilityOverflowSeconds, v), 10f, 7.5f, 5f), new[] { "Bonus after 10 s full", "Bonus after 7.5 s full", "Bonus after 5 s full" }),
            new(ArenaMetaUpgrade.QuickStart, "QUICK START", "Start each run with one random level 1 round upgrade.", 35, UIPreviewShape.Star, new Color(255, 226, 130),
                Ranked("quick-start", v => StatModifier.Add(ArenaMetaStats.QuickStartUpgrades, v), 1f), new[] { "1 random upgrade" }),
            new(ArenaMetaUpgrade.Reroll, "REROLL", "Draw new level-up cards. Uses per run.", 25, UIPreviewShape.ThinRing, new Color(140, 210, 255),
                Ranked("reroll", v => StatModifier.Add(ArenaMetaStats.Rerolls, v), 1f, 2f, 3f), new[] { "1 reroll per run", "2 rerolls per run", "3 rerolls per run" }),
            new(ArenaMetaUpgrade.Banish, "BANISH", "Remove an offered upgrade from the rest of the run. Uses per run.", 30, UIPreviewShape.Bar, new Color(255, 150, 170),
                Ranked("banish", v => StatModifier.Add(ArenaMetaStats.Banishes, v), 1f, 2f, 3f), new[] { "1 banish per run", "2 banishes per run", "3 banishes per run" }),
        };

        public static int Count => All.Length;

        /// <summary>What rank <paramref name="rank"/> (1-based) of module <paramref name="index"/> gives: its rank line, else its effects as text.</summary>
        public static string RankLine(int index, int rank)
        {
            var module = All[index];
            if (rank < 1 || rank > module.MaxRank) return string.Empty;
            if (module.RankLines != null && rank - 1 < module.RankLines.Length) return module.RankLines[rank - 1];
            return string.Join(", ", System.Linq.Enumerable.Select(module.Ranks[rank - 1].Effects, Codex.VectorCodexContent.Describe));
        }

        private static readonly ModifierDefinition[][] RankTable = Array.ConvertAll(All, module => module.Ranks);

        /// <summary>A module's rank: the saved rank, at least 1 once it is owned (or equipped), 0 otherwise.</summary>
        public static int Rank(in ArenaMetaProgressionComponent meta, int[] ranks, int index)
        {
            if (index < 0 || index >= All.Length) return 0;
            bool held = ModifierFlags.Has(meta.UnlockedMetaMask, index) || ModifierFlags.Has(meta.EquippedMetaMask, index);
            if (!held) return 0;
            int saved = ranks != null && index < ranks.Length ? ranks[index] : 0;
            return Math.Clamp(saved, 1, MaxRankOf(index));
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

        public static int PriceOfRank(int index, int rank) => RankedModifiers.PriceOfRank(All[index].Price, rank, MultipliersOf(index));

        /// <summary>CORE for the next rank of a module, or -1 when it is at max rank.</summary>
        public static int NextPrice(in ArenaMetaProgressionComponent meta, int[] ranks, int index) =>
            index < 0 || index >= All.Length ? -1 : RankedModifiers.NextRankPrice(All[index].Price, IsOwned(meta, index) ? Rank(meta, ranks, index) : 0, MultipliersOf(index));

        /// <summary>CORE for every rank of every module.</summary>
        public static int TotalPrice()
        {
            int total = 0;
            for (int i = 0; i < All.Length; i++) total += RankedModifiers.TotalPrice(All[i].Price, MultipliersOf(i));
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
            if (!RankedModifiers.TryBuyNextRank(ref meta.Currency, ref rank, All[index].Price, MultipliersOf(index))) return false;
            ranks[index] = rank;
            return true;
        }

        /// <summary>Inventory: equips/unequips an owned module.</summary>
        public static bool ToggleEquipped(ref ArenaMetaProgressionComponent meta, int index) =>
            ModifierFlags.TryToggleEquipped(meta.UnlockedMetaMask, ref meta.EquippedMetaMask, index);
    }
}
