using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>How hard one DIVE segment is (all from <see cref="DigDiveRules.Tier"/>; never decreases with depth).</summary>
    public readonly struct DigDiveTier
    {
        public int Segment { get; init; }
        /// <summary>0 = the first pass through TOPSOIL / CAVERNS / MAGMA DEEP, 1 = the second (harder modifiers), ...</summary>
        public int Loop { get; init; }
        public int BiomeIndex { get; init; }
        /// <summary>Creature health and speed scale (the factories' toughness).</summary>
        public float EnemyToughness { get; init; }
        /// <summary>Biome creatures added on top of what the level generator placed.</summary>
        public int ExtraCritters { get; init; }
        /// <summary>Share (0..1) of the segment's diggable rock hardened one step (patches, see DigDiveGenerator).</summary>
        public float HardRockShare { get; init; }
        /// <summary>Stone may harden into diorite (pickaxe only chips it: drill work).</summary>
        public bool VeryHardRock { get; init; }
        /// <summary>Fuel canisters lying in the segment.</summary>
        public int FuelCanisters { get; init; }
        /// <summary>Air seconds drained per second.</summary>
        public float AirDrain { get; init; }
        /// <summary>threat:new creatures (on the route, hunting by sound) from this loop on.</summary>
        public bool Hunters { get; init; }
    }

    /// <summary>What a DIVE carries from one segment into the next (the player, the run with its air and perks).</summary>
    public sealed class DigDiveState
    {
        public int Seed;
        /// <summary>0-based segment of the shaft to build.</summary>
        public int Segment;
        /// <summary>The player as they dropped out of the last segment; null on the first one (fresh loadout).</summary>
        public DigPlayerComponent? Player;
        public float Health;
        public float MaxHealth;
        /// <summary>The run so far (clock, kills, deepest point, air, perk state); null = a fresh dive.</summary>
        public DigRunComponent? Run;
        /// <summary>First-sighting callouts already shown this dive (once per dive, not per segment).</summary>
        public HashSet<string> SeenCallouts = new HashSet<string>();

        public static DigDiveState New(int seed, int segment = 0) => new DigDiveState { Seed = seed, Segment = Math.Max(0, segment) };

        public int SegmentSeed => DigDiveRules.SegmentSeed(Seed, Segment);
    }

    /// <summary>
    /// DIVE (2026-12-15): an endless descent. The shaft is built one segment at a time (a 2 x 3 room-template level,
    /// <see cref="Columns"/> x <see cref="Rows"/>), the next one prefetched while this one is played; its bottom is an
    /// open drop shaft, and falling out of it builds the next segment with everything carried. Two segments per
    /// biome (TOPSOIL, STONE CAVERNS, MAGMA DEEP), then the biomes cycle with harder modifiers (<see cref="Tier"/>).
    /// The drill burns fuel (canisters lie about, fewer deeper; FUEL CELL perk); air drains, a perk every 25 m gives
    /// some back. Best depth is the score (<see cref="DigMetaState.DiveBestMetres"/>). Numbers untuned.
    /// </summary>
    public static class DigDiveRules
    {
        public const int Columns = 2, Rows = 3;
        public const int SegmentsPerBiome = 2;
        public static int SegmentsPerLoop => SegmentsPerBiome * DigShiftRules.Biomes.Length;
        public static Point SegmentSize => DigLevelGenerator.LevelSize(Columns, Rows);
        /// <summary>World pixels from a segment's top (its SurfaceY) to its bottom: the depth each segment adds.</summary>
        public static int SegmentDepthPixels => SegmentSize.Y - DigLevelGenerator.Ceiling;
        /// <summary>The floor of the old fixed 360 x 2400 dive map (metres), for reference.</summary>
        public const int OldMapBottomMetres = (2400 - 4 - 28) / (int)DigBiomes.PixelsPerMetre;

        // Air and perks.
        public const float Oxygen = 75f;
        public const float PerkEveryMetres = 25f;
        public static float PerkEvery => PerkEveryMetres * DigBiomes.PixelsPerMetre;

        // Drill fuel (the shift's burn rate, DigShiftRules.FuelPerSecond: a full tank = 25 s of drilling).
        public const float FuelTank = 100f;
        public const float CanisterFuel = 35f;
        public const float FuelCellBonus = 30f;
        public const float FuelTankMax = 250f;
        public const string OutOfFuelText = "DRILL OUT OF FUEL  -  FIND A CANISTER";

        // The drop shaft out of a segment's bottom (half width, px) and how far into it the next segment starts.
        public const int DropHalfWidth = 7;
        public const int DropTriggerFromBottom = 4; // the player's feet this close to the bottom row

        // Difficulty per segment (monotonic: DigDiveTests checks).
        public const float EnemyToughnessPerSegment = 0.10f, EnemyToughnessMax = 3f;
        public const int ExtraCrittersPerSegment = 1, ExtraCrittersMax = 10;
        public const float HardRockPerSegment = 0.05f, HardRockMax = 0.55f;
        public const int FuelCanistersStart = 4, FuelCanistersMin = 1, FuelCanisterLostEvery = 2;
        public const float AirDrainPerLoop = 0.15f, AirDrainMax = 1.6f;
        public const int HuntersFromLoop = 1, VeryHardRockFromLoop = 1;

        // Perk caps: FAST BIT can be taken FastBitSteps.Length times, each step smaller (interval x step).
        public static readonly float[] FastBitSteps = { 0.8f, 0.85f, 0.9f };
        public const int WideBitMaxRadius = 6;
        public const int StrongPickMaxRadius = 9;

        public static DigDiveTier Tier(int segment)
        {
            segment = Math.Max(0, segment);
            int loop = segment / SegmentsPerLoop;
            return new DigDiveTier
            {
                Segment = segment,
                Loop = loop,
                BiomeIndex = segment % SegmentsPerLoop / SegmentsPerBiome,
                EnemyToughness = Math.Min(EnemyToughnessMax, 1f + EnemyToughnessPerSegment * segment),
                ExtraCritters = Math.Min(ExtraCrittersMax, ExtraCrittersPerSegment * segment),
                HardRockShare = Math.Min(HardRockMax, HardRockPerSegment * segment),
                VeryHardRock = loop >= VeryHardRockFromLoop,
                FuelCanisters = Math.Max(FuelCanistersMin, FuelCanistersStart - segment / FuelCanisterLostEvery),
                AirDrain = Math.Min(AirDrainMax, 1f + AirDrainPerLoop * loop),
                Hunters = loop >= HuntersFromLoop,
            };
        }

        public static int SegmentSeed(int seed, int segment) => unchecked(seed * 31 + segment * 7919 + 101);

        /// <summary>The level spec of segment <paramref name="segment"/> (same seed and segment = same segment; the
        /// prefetcher keys on it).</summary>
        public static DigLevelSpec SpecFor(int seed, int segment)
        {
            var tier = Tier(segment);
            return new DigLevelSpec
            {
                Seed = SegmentSeed(seed, tier.Segment),
                BiomeIndex = tier.BiomeIndex,
                Station = false,
                Richness = 1f + DigShiftRules.RichnessPerLevel * (tier.Segment % SegmentsPerBiome),
                Columns = Columns,
                Rows = Rows,
                Threat = tier.Hunters ? DigThreatMode.New : DigThreatMode.Classic,
                LevelInBiome = Math.Min(DigShiftRules.LevelsPerBiome - 1, tier.Segment % SegmentsPerBiome + tier.Loop),
                DiveSegment = tier.Segment,
            };
        }

        /// <summary>Depth (px) of the segments above <paramref name="segment"/>.</summary>
        public static float DepthOffset(int segment) => Math.Max(0, segment) * (float)SegmentDepthPixels;

        /// <summary>The first perk depth (px) after <paramref name="depth"/> (a dive started deeper keeps the 25 m grid).</summary>
        public static float NextPerkDepthAfter(float depth) => (MathF.Floor(Math.Max(0f, depth) / PerkEvery) + 1f) * PerkEvery;

        /// <summary>The segment's arrival line: biome and depth (plain).</summary>
        public static string ArrivalText(DigDiveTier tier, int metres) =>
            tier.Loop > 0 && tier.Segment % SegmentsPerLoop == 0
                ? $"{DigShiftRules.Biomes[tier.BiomeIndex].Name}  -  {metres}M  -  HARDER ROCK, CREATURES HUNT BY SOUND"
                : $"{DigShiftRules.Biomes[tier.BiomeIndex].Name}  -  {metres}M";

        /// <summary>The report line under the outcome: "DEPTH 312M - BEST 340M" (best includes this dive).</summary>
        public static string DepthLine(DigRunComponent run)
        {
            int metres = DigBiomes.Metres(run.MaxDepth);
            return $"DEPTH {metres}M - BEST {Math.Max(metres, run.DiveBestBefore)}M";
        }

        /// <summary>This dive went deeper than the best before it.</summary>
        public static bool NewBest(DigRunComponent run) => DigBiomes.Metres(run.MaxDepth) > run.DiveBestBefore;
    }
}
