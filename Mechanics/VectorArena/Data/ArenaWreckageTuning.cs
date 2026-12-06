using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// WRECKAGE (2026-12-05 prototype, general feature, off by default, never in Story): a killed enemy breaks into a few
    /// glowing pieces of its own outline that stay for a while. Enemy shots stop on them (a piece takes a few shots,
    /// then shatters), player shots and the player pass through, enemies that navigate steer round them (local avoidance: they do not block an enemy's line of sight).
    /// Bosses leave none. Sandbox HOOKS page (WRECKAGE row) or the scenario key wreckage.
    /// </summary>
    public static class ArenaWreckageTuning
    {
        public const float Lifetime = 8f;
        /// <summary>The last stretch of the lifetime flickers (crisp on/off, faster towards the end).</summary>
        public const float FlickerSeconds = 1.4f;
        /// <summary>At most this many pieces in the arena; the oldest go first.</summary>
        public const int MaxSegments = 24;
        public const int MinPieces = 2, MaxPieces = 4;
        /// <summary>The outline is this much bigger than the enemy glyph (pieces of a 24 px enemy are ~17-25 px long).</summary>
        public const float OutlineScale = 1.2f;
        /// <summary>Enemies smaller than this (Splitter children) leave nothing.</summary>
        public const float MinEnemySize = 16f;
        public const float HalfThickness = 2f;
        /// <summary>Enemy shots one piece stops before it shatters.</summary>
        public const int HitsPerPiece = 3;
        /// <summary>Break-apart motion: pieces fly out this fast and slow down (drag), turning a little.</summary>
        public const float BurstSpeedMin = 55f, BurstSpeedMax = 95f, BurstSpin = 2.2f, Drag = 9f;

        public const float ImpactSeconds = .18f;
        public const float ShatterSeconds = .3f;

        /// <summary>The wreck colour: the enemy's, lifted if it is too dark to read on the floor, then dimmed.</summary>
        public static Color PieceColor(Color enemy)
        {
            float luminance = (.299f * enemy.R + .587f * enemy.G + .114f * enemy.B) / 255f;
            Color lifted = luminance < .35f ? Color.Lerp(enemy, new Color(170, 176, 196), .55f) : enemy;
            return Color.Lerp(lifted, new Color(34, 24, 42), .3f);
        }
    }
}
