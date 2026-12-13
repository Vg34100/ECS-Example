using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// WRECKAGE (2026-12-05 prototype, general feature, off by default, never in Story): a killed enemy leaves ONE wreck,
    /// its complete outline (same shape, size and rotation it died with) as a hollow, dimmed wireframe, in place. Live
    /// enemies are filled shapes; wrecks are empty outlines. Enemy shots stop on its edge (a spark); after
    /// <see cref="HitsPerWreck"/> it shatters. Player shots and the player pass through; enemies steer round it (local
    /// avoidance: it does not block line of sight). Bosses and tiny enemies leave none; a wreck dropped on top of another
    /// is skipped. Sandbox FEATURES page (WRECKAGE row) or the scenario key wreckage.
    /// (2026-12-06: was 2-4 flying pieces of the outline, up to 24 in play: the user found it noisy.)
    /// </summary>
    public static class ArenaWreckageTuning
    {
        public const float Lifetime = 8f;
        /// <summary>The last stretch of the lifetime flickers (crisp on/off, faster towards the end).</summary>
        public const float FlickerSeconds = 1.4f;
        /// <summary>At most this many wrecks in the arena; the oldest flickers out first.</summary>
        public const int MaxWrecks = 8;
        /// <summary>Enemies smaller than this (Splitter children) leave nothing.</summary>
        public const float MinEnemySize = 16f;
        /// <summary>Half the solid thickness of an edge (shots stop within this of the line).</summary>
        public const float HalfThickness = 1.5f;
        /// <summary>Drawn line width (world px).</summary>
        public const float LineWidth = 1.5f;
        /// <summary>Enemy shots one wreck stops before it shatters.</summary>
        public const int HitsPerWreck = 4;

        public const float ImpactSeconds = .18f;
        /// <summary>The break: the edges snap apart and are gone within this.</summary>
        public const float ShatterSeconds = .28f;

        /// <summary>The wreck colour: the enemy's, lifted if it is too dark to read on the floor, then dimmed.</summary>
        public static Color PieceColor(Color enemy)
        {
            float luminance = (.299f * enemy.R + .587f * enemy.G + .114f * enemy.B) / 255f;
            Color lifted = luminance < .35f ? Color.Lerp(enemy, new Color(170, 176, 196), .55f) : enemy;
            return Color.Lerp(lifted, new Color(34, 24, 42), .3f);
        }
    }
}
