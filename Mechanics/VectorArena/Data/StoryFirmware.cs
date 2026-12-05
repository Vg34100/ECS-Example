using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Story Firmware Updater tracks (screen 15): 0 hull, 1 primary weapon, 2 ability unit. 1 SP per rank.</summary>
    public static class StoryFirmware
    {
        public const int Hull = 0, Primary = 1, Ability = 2;
        public const int MaxRank = 3, PricePerRank = 1;

        /// <summary>Story hull: base HP plus this much per Hull rank (one heart = 2 HP); thrust grows a little too.</summary>
        public const float BaseHull = 6f, HullPerRank = 2f, ThrustPerRank = 6f;
        /// <summary>Primary firmware: ProjectileDamage per rank (see ArenaWeaponSystem.ShotDamage) and one fire-rate level per rank.</summary>
        public const float DamagePerRank = .4f;
        /// <summary>Ability firmware: the ability interval falls from Base by PerRank (never below Min).</summary>
        public const float AbilityIntervalBase = 7.5f, AbilityIntervalPerRank = 1.1f, AbilityIntervalMin = 2.5f;

        public static readonly string[] Names = { "SHIP HULL", "PRIMARY WEAPON", "ABILITY UNIT" };
        public static readonly string[] Details =
        {
            "Increase max hull and thrust speed.",
            "Increase primary weapon damage and fire rate.",
            "Reduce ability cooldown and increase burst potency.",
        };
        public static readonly UIPreviewShape[] Shapes = { UIPreviewShape.Octagon, UIPreviewShape.Triangle, UIPreviewShape.Hexagon };
        public static readonly Color[] Colors = { new Color(201, 128, 132), new Color(245, 239, 184), new Color(178, 121, 235) };

        public static float HullAt(int rank) => BaseHull + rank * HullPerRank;
        public static float AbilityIntervalAt(int rank) => System.Math.Max(AbilityIntervalMin, AbilityIntervalBase - rank * AbilityIntervalPerRank);
    }
}
