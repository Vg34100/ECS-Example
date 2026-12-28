using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Rank-aware icons for the round upgrades (temp-explain.md "round upgrades"): the glyph count, size or fill shows the level.
    /// Level-up cards show the rank the card would give; the sandbox table shows the current rank.
    /// </summary>
    public static class ArenaUpgradeIcons
    {
        /// <summary>Icon for <paramref name="upgrade"/> at <paramref name="rank"/>, clamped to 1..max rank.</summary>
        public static UIPreviewIcon Icon(ArenaUpgradeKind upgrade, int rank)
        {
            int r = Math.Clamp(rank, 1, ArenaProgressionSystem.UpgradeMaxRank(upgrade));
            return upgrade switch
            {
                // "Faster shots": rounded vertical rectangles, one per level.
                ArenaUpgradeKind.RapidFire => Row(UIPreviewShape.Capsule, r),
                // "Stronger shots": squares, one per level.
                ArenaUpgradeKind.PowerShot => Row(UIPreviewShape.RoundedSquare, r),
                // "Extra bullet": circles, one per level.
                ArenaUpgradeKind.SpreadShot => Row(UIPreviewShape.Circle, r),
                // Piercing: arrows stacked vertically.
                ArenaUpgradeKind.PiercingRounds => new UIPreviewIcon(UIPreviewShape.Chevron, r, UIIconLayout.Column),
                // Projectile speed: right-pointing bolts.
                ArenaUpgradeKind.SwiftBolts => new UIPreviewIcon(UIPreviewShape.Triangle, r, UIIconLayout.Row, rotation: MathHelper.PiOver2),
                // Recharge upgrades: an incomplete ring that closes with each level (the doc's "incomplete circular segments").
                ArenaUpgradeKind.AbilityCapacitor => new UIPreviewIcon(UIPreviewShape.Arc, r, UIIconLayout.Radial, slots: 4),
                ArenaUpgradeKind.RayCapacitor => new UIPreviewIcon(UIPreviewShape.Arc, r, UIIconLayout.Radial, leadShape: UIPreviewShape.Diamond, slots: 4),
                // Blast radius: a core with one more ring per level.
                ArenaUpgradeKind.BlastRadius => new UIPreviewIcon(UIPreviewShape.ThinRing, r, UIIconLayout.Concentric, leadShape: UIPreviewShape.Circle),
                // Dash: chevrons pointing right (>>).
                ArenaUpgradeKind.DashDrive => new UIPreviewIcon(UIPreviewShape.Chevron, r, UIIconLayout.Row, rotation: MathHelper.PiOver2),
                // Bouncing: angled lines.
                ArenaUpgradeKind.BouncingShots => Row(UIPreviewShape.Slash, r),
                // Larger shots: progressively larger hollow circles.
                ArenaUpgradeKind.LargerShots => new UIPreviewIcon(UIPreviewShape.ThinRing, r, UIIconLayout.Growing),
                // Longer range: horizontal bars of increasing length.
                ArenaUpgradeKind.LongerRange => new UIPreviewIcon(UIPreviewShape.Bar, r, UIIconLayout.Bars),
                // Critical: four-point stars.
                ArenaUpgradeKind.CriticalShot => Row(UIPreviewShape.Star, r),
                // Explosive: a circle surrounded by more tiny dots each level (4/6/8).
                ArenaUpgradeKind.ExplosiveShots => new UIPreviewIcon(UIPreviewShape.Circle, 2 + 2 * r, UIIconLayout.Orbit, leadShape: UIPreviewShape.Circle),
                // Splitting: a dot that branches, one more branch per level (• < <).
                ArenaUpgradeKind.SplittingShots => new UIPreviewIcon(UIPreviewShape.Fork, r, UIIconLayout.Row, leadShape: UIPreviewShape.Circle),
                // Homing: a circle with curved lines.
                ArenaUpgradeKind.HomingShots => new UIPreviewIcon(UIPreviewShape.Hook, r, UIIconLayout.Row, leadShape: UIPreviewShape.Circle),
                // Knockback: a square followed by increasingly long lines.
                ArenaUpgradeKind.Knockback => new UIPreviewIcon(UIPreviewShape.Bar, r, UIIconLayout.Bars, leadShape: UIPreviewShape.RoundedSquare),
                // Execution: a partially filled square; the fill tracks the 15/25/35% threshold (doubled so it reads at a glance).
                ArenaUpgradeKind.Execution => new UIPreviewIcon(UIPreviewShape.RoundedSquare, 1, UIIconLayout.Single, .9f, fill: ExecutionFill(r)),
                // Reinforced Hull (+1 max hull per level, 4 levels): plus signs.
                ArenaUpgradeKind.ReinforcedHull => Row(UIPreviewShape.Plus, r),
                // vr2: Deflector = a hexagon core with one ring per level; Uplink = a closing ring of three arcs; Loyalty = allies
                // orbiting a core (one more per level); Sidearm = diamonds; Heavy Rounds = growing octagons; Salvage = magnet rings.
                ArenaUpgradeKind.Deflector => new UIPreviewIcon(UIPreviewShape.ThinRing, r, UIIconLayout.Concentric, leadShape: UIPreviewShape.Hexagon),
                ArenaUpgradeKind.Uplink => new UIPreviewIcon(UIPreviewShape.Arc, r, UIIconLayout.Radial, leadShape: UIPreviewShape.Circle, slots: 3),
                ArenaUpgradeKind.Loyalty => new UIPreviewIcon(UIPreviewShape.Circle, 1 + r, UIIconLayout.Orbit, leadShape: UIPreviewShape.Diamond),
                ArenaUpgradeKind.Sidearm => Row(UIPreviewShape.Diamond, r),
                ArenaUpgradeKind.HeavyRounds => new UIPreviewIcon(UIPreviewShape.Octagon, r, UIIconLayout.Growing),
                ArenaUpgradeKind.Salvage => new UIPreviewIcon(UIPreviewShape.ThinRing, r, UIIconLayout.Concentric, leadShape: UIPreviewShape.Diamond),
                ArenaUpgradeKind.OverclockPlating => Row(UIPreviewShape.Plus, r),
                // Rare one-rank upgrades keep their single glyph.
                _ => UIPreviewIcon.Single(ArenaProgressionSystem.UpgradePreview(upgrade))
            };
        }

        /// <summary>Execution's thresholds (15/25/35%) doubled into the icon's fill fraction.</summary>
        public static float ExecutionFill(int rank) => rank switch { <= 1 => .3f, 2 => .5f, _ => .7f };

        /// <summary>What a level-up card offers: the next rank (capped at max).</summary>
        public static int OfferedRank(ArenaUpgradeKind upgrade, int currentRank) =>
            Math.Clamp(currentRank + 1, 1, ArenaProgressionSystem.UpgradeMaxRank(upgrade));

        /// <summary>An evolution's icon: its base upgrade at max rank inside the evolution's halo glyph.</summary>
        public static UIPreviewIcon EvolvedIcon(ArenaEvolutionKind kind)
        {
            var definition = ArenaEvolutions.Get(kind);
            var icon = Icon(definition.Base, ArenaProgressionSystem.UpgradeMaxRank(definition.Base));
            icon.Scale *= .78f; // room for the halo
            icon.Halo = definition.Halo;
            return icon;
        }

        /// <summary>The base upgrade's colour pushed toward the EVOLVED accent, so the card reads as related but transformed.</summary>
        public static Color EvolvedColor(ArenaEvolutionKind kind) =>
            Color.Lerp(ArenaProgressionSystem.UpgradeColor(ArenaEvolutions.Get(kind).Base), ArenaEvolutionTuning.Accent, .45f);

        private static UIPreviewIcon Row(UIPreviewShape shape, int count) => new UIPreviewIcon(shape, count, UIIconLayout.Row);
    }
}
