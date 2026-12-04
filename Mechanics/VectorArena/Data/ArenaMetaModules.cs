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

    public sealed record ArenaMetaModule(ArenaMetaUpgrade Kind, string Name, string Description, int Price, UIPreviewShape Shape, Color Color, ModifierDefinition Modifier);

    /// <summary>
    /// The Arcade meta modules (home > META SHOP / META INVENTORY): price, text, look and effect of each.
    /// Index i is <see cref="ArenaMetaUpgrade"/> value i and bit i of the saved Unlocked/EquippedMetaMask.
    /// </summary>
    public static class ArenaMetaModules
    {
        public static readonly ArenaMetaModule[] All =
        {
            new(ArenaMetaUpgrade.FireCircuit, "FIRE CIRCUIT", "Faster primary weapon cadence.", 8, UIPreviewShape.Circle, new Color(245, 239, 184),
                new ModifierDefinition("fire-circuit", StatModifier.Add(ArenaMetaStats.FireRateLevel, 1f))),
            new(ArenaMetaUpgrade.HullPlating, "HULL PLATING", "Increase maximum hull integrity.", 12, UIPreviewShape.Octagon, new Color(201, 128, 132),
                new ModifierDefinition("hull-plating", StatModifier.Add(ArenaMetaStats.MaxHealth, 2f))),
            new(ArenaMetaUpgrade.BombCell, "BOMB CELL", "Improve bomb recharge and blast output.", 16, UIPreviewShape.Hexagon, new Color(255, 163, 92),
                new ModifierDefinition("bomb-cell", StatModifier.Add(ArenaMetaStats.AbilityInterval, -2f))),
            new(ArenaMetaUpgrade.RayCapacitor, "RAY CAPACITOR", "Shorten secondary weapon recovery.", 20, UIPreviewShape.Diamond, new Color(183, 219, 255),
                new ModifierDefinition("ray-capacitor", StatModifier.Set(ArenaMetaStats.SecondaryInterval, .85f))),
            new(ArenaMetaUpgrade.DashCore, "DASH CORE", "Shorten dash recovery time.", 24, UIPreviewShape.Triangle, new Color(157, 226, 213),
                new ModifierDefinition("dash-core", StatModifier.Set(ArenaMetaStats.DashCooldown, .42f))),
            new(ArenaMetaUpgrade.KineticDrive, "KINETIC DRIVE", "Increase base movement speed.", 28, UIPreviewShape.Plus, new Color(124, 228, 240),
                new ModifierDefinition("kinetic-drive", StatModifier.Add(ArenaMetaStats.MoveSpeed, 30f))),
            new(ArenaMetaUpgrade.MagnetLens, "MAGNET LENS", "Increase XP pickup magnet range.", 32, UIPreviewShape.Pentagon, new Color(178, 121, 235),
                new ModifierDefinition("magnet-lens", StatModifier.Set(ArenaMetaStats.MagnetRange, 145f))),
            new(ArenaMetaUpgrade.ScoreRelay, "SCORE RELAY", "Increase score earned from every run.", 36, UIPreviewShape.RoundedSquare, new Color(255, 215, 115),
                new ModifierDefinition("score-relay", StatModifier.Multiply(ArenaMetaStats.ScoreMultiplier, 1.2f))),
        };

        public static int Count => All.Length;

        private static readonly ModifierDefinition[] Modifiers = Array.ConvertAll(All, module => module.Modifier);

        /// <summary>A stat after the equipped modules: <paramref name="baseValue"/> is the unmodified value.</summary>
        public static float Resolve(in ArenaMetaProgressionComponent meta, string statId, float baseValue) =>
            ModifierApplier.Resolve(Modifiers, meta.EquippedMetaMask, statId, baseValue);

        public static bool IsOwned(in ArenaMetaProgressionComponent meta, int index) => ModifierFlags.Has(meta.UnlockedMetaMask, index);
        public static bool IsEquipped(in ArenaMetaProgressionComponent meta, int index) => ModifierFlags.Has(meta.EquippedMetaMask, index);

        /// <summary>Shop: unlocks a locked module if CORE covers its price. Buying does not equip.</summary>
        public static bool TryBuy(ref ArenaMetaProgressionComponent meta, int index) =>
            index >= 0 && index < All.Length && ModifierFlags.TryPurchase(ref meta.UnlockedMetaMask, ref meta.Currency, index, All[index].Price);

        /// <summary>Inventory: equips/unequips an owned module.</summary>
        public static bool ToggleEquipped(ref ArenaMetaProgressionComponent meta, int index) =>
            ModifierFlags.TryToggleEquipped(meta.UnlockedMetaMask, ref meta.EquippedMetaMask, index);
    }
}
