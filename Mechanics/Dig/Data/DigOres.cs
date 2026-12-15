using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One mineable ore: what it is called, which cell it is, how it looks and what it pays.</summary>
    public sealed class DigOre
    {
        public string Name { get; init; }
        public DigCellType Cell { get; init; }
        /// <summary>Biome index it belongs to (0 TOPSOIL, 1 STONE CAVERNS, 2 MAGMA DEEP), or -1 for the common ores.</summary>
        public int Biome { get; init; } = -1;
        /// <summary>Gold (credits) per mined cell as a multiple of the biome's <see cref="DigBiome.GoldPerCell"/> (0 = pays iron).</summary>
        public int GoldMultiplier { get; init; }
        /// <summary>True: pays <see cref="DigBiome.IronPerCell"/> iron instead of gold.</summary>
        public bool PaysIron { get; init; }
        public int Toughness { get; init; }
        /// <summary>Ore colours: veins/nuggets (main), highlight, shadow. The hand-drawn tile in Content/Dig/Art/ores.png
        /// uses the same family.</summary>
        public Color Main { get; init; }
        public Color Light { get; init; }
        public Color Dark { get; init; }
        /// <summary>Frame of the ore in ores.png (16x16 tiles, left to right).</summary>
        public int Atlas { get; init; }
    }

    /// <summary>
    /// The ore table. IRON is the common ore everywhere (pays iron, the upgrade currency); GOLD is the common credit ore.
    /// Each biome also has a signature ore: COBALT and EMBERITE pay twice the biome's gold price, COPPER the same as gold
    /// (economy pass 2026-12-15: TOPSOIL pays little, depth pays the debt). COPPER (TOPSOIL),
    /// COBALT (STONE CAVERNS), EMBERITE (MAGMA DEEP). Signature ore replaces part of the gold, so a level's value goes up
    /// a little and each biome has its own look (DigLevelGenerator / DigPocketPlanner place it).
    /// </summary>
    public static class DigOres
    {
        /// <summary>Share of a biome's route gold specks / pocket vein gold that becomes the biome's signature ore.</summary>
        public const double SignatureShareRoute = 0.35;
        public const double SignatureShareVein = 0.5;

        public static readonly DigOre Iron = new DigOre
        {
            Name = "IRON", Cell = DigCellType.Iron, PaysIron = true, Toughness = 8, Atlas = 0,
            Main = new Color(160, 84, 58), Light = new Color(204, 124, 86), Dark = new Color(96, 52, 44),
        };
        public static readonly DigOre Gold = new DigOre
        {
            Name = "GOLD", Cell = DigCellType.Gold, GoldMultiplier = 1, Toughness = 4, Atlas = 1,
            Main = new Color(230, 180, 48), Light = new Color(255, 228, 112), Dark = new Color(156, 104, 26),
        };
        public static readonly DigOre Copper = new DigOre
        {
            Name = "COPPER", Cell = DigCellType.Copper, Biome = 0, GoldMultiplier = 1, Toughness = 6, Atlas = 2, // multiplier 2 before the economy pass: TOPSOIL pays little
            Main = new Color(208, 114, 66), Light = new Color(248, 172, 122), Dark = new Color(140, 70, 44),
        };
        public static readonly DigOre Cobalt = new DigOre
        {
            Name = "COBALT", Cell = DigCellType.Cobalt, Biome = 1, GoldMultiplier = 2, Toughness = 12, Atlas = 3,
            Main = new Color(98, 138, 216), Light = new Color(172, 202, 250), Dark = new Color(52, 74, 146),
        };
        public static readonly DigOre Emberite = new DigOre
        {
            Name = "EMBERITE", Cell = DigCellType.Emberite, Biome = 2, GoldMultiplier = 2, Toughness = 14, Atlas = 4,
            Main = new Color(238, 98, 34), Light = new Color(255, 172, 72), Dark = new Color(132, 34, 20),
        };

        public static readonly DigOre[] All = { Iron, Gold, Copper, Cobalt, Emberite };

        /// <summary>The ore row for <paramref name="cell"/>, or null (rock, gem, crystal, magma...).</summary>
        public static DigOre Of(DigCellType cell) => cell switch
        {
            DigCellType.Iron => Iron,
            DigCellType.Gold => Gold,
            DigCellType.Copper => Copper,
            DigCellType.Cobalt => Cobalt,
            DigCellType.Emberite => Emberite,
            _ => null,
        };

        /// <summary>True for the table's ores (iron, gold and the signature ores; not gem or crystal).</summary>
        public static bool IsOre(DigCellType cell) => Of(cell) != null;

        /// <summary>True for anything a pickaxe turns into value: the table's ores, crystal and gem.</summary>
        public static bool IsValuable(DigCellType cell) => IsOre(cell) || cell == DigCellType.Crystal || cell == DigCellType.Gem;

        /// <summary>The signature ore of a biome index (0..2).</summary>
        public static DigOre Signature(int biome) => biome switch { 0 => Copper, 1 => Cobalt, _ => Emberite };

        public static DigOre Signature(DigBiome biome) => Signature(BiomeIndex(biome));

        public static int BiomeIndex(DigBiome biome) => biome == DigBiomes.Deep ? 2 : biome == DigBiomes.Caverns ? 1 : 0;

        /// <summary>Gold (credits) one mined <paramref name="cell"/> pays in <paramref name="biome"/>.</summary>
        public static int GoldValue(DigCellType cell, DigBiome biome)
        {
            if (cell == DigCellType.Crystal) return biome.CrystalGold;
            if (cell == DigCellType.Gem) return biome.GemGold;
            var ore = Of(cell);
            if (ore == null || ore.PaysIron) return 0;
            return biome.GoldPerCell * ore.GoldMultiplier;
        }

        /// <summary>Iron one mined <paramref name="cell"/> pays in <paramref name="biome"/>.</summary>
        public static int IronValue(DigCellType cell, DigBiome biome)
        {
            var ore = Of(cell);
            return ore != null && ore.PaysIron ? biome.IronPerCell : 0;
        }

        /// <summary>
        /// Gold or the biome's signature ore for a gold cell at (x, y): coherent noise patches, so signature ore comes in
        /// veins, not salt. Uses no random draws, so level layouts stay the same per seed. <paramref name="share"/> is the
        /// rough fraction that turns into signature ore (the value noise is centred on 0.5, spread ~0.2).
        /// </summary>
        public static DigCellType GoldOrSignature(int biome, int x, int y, int seed, double share) =>
            DigWorldGenerator.FractalNoise(x * 0.11f, y * 0.11f, seed + 4241, 2, 0.5f) < 0.5f + (float)(share - 0.5) * 0.45f
                ? Signature(biome).Cell : DigCellType.Gold;
    }
}
