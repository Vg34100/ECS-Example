using System;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// LOAD-BEARING rock numbers (DigCollapse). How far rock can reach sideways from what holds it up:
    /// span = <see cref="Strength.BaseSpan"/> + <see cref="Strength.PerRow"/> x layer thickness (capped at
    /// <see cref="RowCap"/>), measured in pixels from the nearest grounded column. A 10 px dirt layer reaches 8 px
    /// (so it can bridge about 16 px), a 10 px stone layer 18 px (about 36 px). Rock with at least
    /// <see cref="PillarDepth"/> solid pixels under it counts as solid ground, so tunnels in thick rock never fall;
    /// thin layers between voids are what you can break.
    /// </summary>
    public static class DigStressTable
    {
        public struct Strength
        {
            public float BaseSpan;
            public float PerRow;
            /// <summary>Warning time multiplier (brittle crystal snaps faster).</summary>
            public float WarningScale;

            public Strength(float baseSpan, float perRow, float warningScale = 1f)
            {
                BaseSpan = baseSpan;
                PerRow = perRow;
                WarningScale = warningScale;
            }
        }

        //                    base  per row  (span of a 10 px layer)
        // Dirt, Gold         3     0.5      8   soft: fails easily, slumps when it lands
        // Iron               6     0.8      14
        // Rock               7     1.0      17
        // Stone, Andesite    8     1.0      18
        // Diorite            9     1.1      20
        // Granite            10    1.2      22
        // Crystal            2     0.4      6   brittle: short warning
        // Loose rubble       1     0.3      4   anything that fell and landed
        // Bedrock, Magma     anchors: always hold, hold up what touches them
        public static Strength Of(DigCellType cell) => cell switch
        {
            DigCellType.Dirt => new Strength(3f, 0.5f),
            DigCellType.Gold => new Strength(3f, 0.5f),
            DigCellType.Iron => new Strength(6f, 0.8f),
            DigCellType.Rock => new Strength(7f, 1f),
            DigCellType.Stone => new Strength(8f, 1f),
            DigCellType.Andesite => new Strength(8f, 1f),
            DigCellType.Diorite => new Strength(9f, 1.1f),
            DigCellType.Granite => new Strength(10f, 1.2f),
            DigCellType.Crystal => new Strength(2f, 0.4f, 0.6f),
            DigCellType.Gem => new Strength(4f, 0.6f, 0.8f),
            DigCellType.Copper => new Strength(4f, 0.6f),
            DigCellType.Cobalt => new Strength(7f, 0.9f),
            DigCellType.Emberite => new Strength(8f, 1f),
            _ => new Strength(8f, 1f),
        };

        public static readonly Strength Loose = new Strength(1f, 0.3f);

        public static bool IsAnchor(DigCellType cell) => cell == DigCellType.Bedrock || cell == DigCellType.Magma;

        /// <summary>Soft cells slump into a heap when they land; hard ones land as a slab.</summary>
        public static bool IsSoft(DigCellType cell) => cell == DigCellType.Dirt || cell == DigCellType.Gold;

        /// <summary>Pixels of solid rock under a cell that make it count as solid ground.</summary>
        public const int PillarDepth = 20;
        /// <summary>Layer thickness counted for the span (thicker counts as this).</summary>
        public const int RowCap = 16;
        /// <summary>The stress search stops here (anything farther fails anyway).</summary>
        public const int MaxCost = 60;

        public static float Span(DigCellType cell, int layerRows, bool loose)
        {
            var s = loose ? Loose : Of(cell);
            return s.BaseSpan + s.PerRow * Math.Min(layerRows, RowCap);
        }

        // ---------- warning (cracks, dust, creaks, then the fall) ----------
        public const float WarningMin = 0.5f;
        public const float WarningMax = 1.5f;
        /// <summary>Extra warning per cell in the failing group (bigger = longer).</summary>
        public const float WarningPerCell = 1f / 400f;
        /// <summary>Cells that join a group already cracking still get at least this long.</summary>
        public const float AddedWarning = 0.35f;
        /// <summary>Loose rubble sliding off an edge.</summary>
        public const float LooseWarning = 0.12f;
        /// <summary>A bomb within reach cuts any warning down to this (0.3 s before 2026-12-15: too quick to read).</summary>
        public const float BlastWarning = 0.6f;
        /// <summary>Bombs shake settled rock loose (it loses its starting tolerance) out to this many blast radii.</summary>
        public const float BlastShakeRadii = 2.5f;
        /// <summary>Rock within this many blast radii is fractured: its span is cut to <see cref="BlastSpanScale"/>, so a
        /// bomb in a ceiling or beside an overhang reliably brings the rock over it down (2026-12-15, untuned).</summary>
        public const float BlastWeakenRadii = 1.6f;
        public const float BlastSpanScale = 0.6f;
        /// <summary>For this long after a blast, rock that starts to fail in its reach counts as the bomb's (telegraphed outline).</summary>
        public const float BlastMarkTime = 3f;
        /// <summary>At most this many settled-but-unsupported cells connected to a blast lose their tolerance with it (DigCollapse.Shake).</summary>
        public const int BlastReleaseCells = 6000;

        public static float Warning(int cells, float scale) => Math.Clamp(WarningMin + cells * WarningPerCell, WarningMin, WarningMax) * scale;

        // ---------- falling bodies ----------
        public const int MaxBodies = 40;
        public const int MaxPieceWidth = 20;
        /// <summary>Groups this small just crumble into debris.</summary>
        public const int ParticleOnlyCells = 3;
        /// <summary>Soft cells slump at most this far when they land.</summary>
        public const int SlumpDistance = 12;
        /// <summary>Fall used when there is no player to copy (the player's fall gravity and cap).</summary>
        public const float DefaultGravity = 478.5f, DefaultMaxFall = 190f;

        // ---------- hits ----------
        /// <summary>Slower than this (relative to the player, or onto an enemy) is just contact, not a hit.</summary>
        public const float MinHitSpeed = 30f;
        /// <summary>Momentum (cells x px/s) a body needs to hurt the player: below it is pebbles.</summary>
        public const float PlayerHurtMomentum = 2500f;
        /// <summary>Momentum for the heavy hit (2 HP).</summary>
        public const float PlayerHeavyMomentum = 9000f;
        /// <summary>Rock is a weapon (2026-12-15: 600 / 6 before; a 20-cell slab at 100 px/s now deals 8, enough for any guard).</summary>
        public const float EnemyMomentumPerDamage = 250f;
        public const int MinEnemyMass = 4;

        /// <summary>0 (pebbles), 1 or 2 HP from a body of <paramref name="mass"/> cells hitting at <paramref name="speed"/> px/s.</summary>
        public static float PlayerDamage(int mass, float speed)
        {
            if (speed < MinHitSpeed) return 0f;
            float momentum = mass * speed;
            return momentum >= PlayerHeavyMomentum ? 2f : momentum >= PlayerHurtMomentum ? 1f : 0f;
        }

        public static float EnemyDamage(int mass, float speed)
            => mass < MinEnemyMass || speed < MinHitSpeed ? 0f : mass * speed / EnemyMomentumPerDamage;

        // ---------- supports (props) ----------
        public const int StartingSupports = 3;
        public const int SupportMaxHeight = 40;
        public const int SupportMinHeight = 4;
        /// <summary>The head plate presses this many cells either side of the post.</summary>
        public const int SupportCapHalfWidth = 2;
        public const int SupportFootHalfWidth = 1;
        public const float SupportHealth = 3f;
        /// <summary>Health per second an enemy touching a prop takes off it.</summary>
        public const float SupportEnemyWear = 1.5f;
        /// <summary>How far from the player's centre (along the aim) a prop goes up.</summary>
        public const float SupportReach = 14f;
    }
}
