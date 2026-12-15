using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// How tough each cell is. <see cref="Toughness"/> is in dig points: a pickaxe bite deals <see cref="PickPower"/>
    /// to every cell in the bite, a drill tick deals <see cref="DrillPowerSoft"/> to soft cells and
    /// <see cref="DrillPowerHard"/> (hardened bit: <see cref="DrillPowerHardBit"/>) to hard ones. A cell that is hit
    /// but not broken keeps its damage (<see cref="DigWorldComponent.CellDamage"/>) and shows cracks, so stone takes a
    /// few bites and the drill slows down in it instead of refusing. 0 = no tool cuts it (bombs still can).
    /// </summary>
    public static class DigMaterials
    {
        public const int PickPower = 6;
        /// <summary>The pickaxe only chips very hard rock (<see cref="VeryHardToughness"/>+: diorite, crystal, gems,
        /// emberite, granite): that is drill (or bomb) work.</summary>
        public const int PickPowerVeryHard = 2;
        public const int VeryHardToughness = 14;
        // The drill (2026-12-15) is the fast tunnelling tool: it out-digs the pickaxe in every material and is the
        // only fast way through very hard rock. Was soft 3 / hard 1 / hardened bit 2 (slower than the pickaxe in stone).
        public const int DrillPowerSoft = 4;
        public const int DrillPowerHard = 3;
        public const int DrillPowerHardBit = 4;

        //                         pick bites (0.18 s)   drill ticks (0.05 s): hard, hard with the hardened bit
        // Dirt, Gold       4      1  (0.18 s)           1  (0.05 s)
        // Iron             8      2  (0.36 s)           2  (0.10 s, soft)
        // Rock             8      2  (0.36 s)           3 / 2  (0.15 / 0.10 s)
        // Stone, Andesite  12     2  (0.36 s)           4 / 3  (0.20 / 0.15 s)
        // Diorite, Crystal 14     7  (1.26 s)           5 / 4  (0.25 / 0.20 s)
        // Granite          16     8  (1.44 s)           6 / 4  (0.30 / 0.20 s)
        public static int Toughness(DigCellType cell) => cell switch
        {
            DigCellType.Dirt => 4,
            DigCellType.Gold => 4,
            DigCellType.Iron => 8,
            DigCellType.Rock => 8,
            DigCellType.Stone => 12,
            DigCellType.Andesite => 12,
            DigCellType.Diorite => 14,
            DigCellType.Crystal => 14,
            DigCellType.Gem => 14,
            DigCellType.Granite => 16,
            DigCellType.Copper or DigCellType.Cobalt or DigCellType.Emberite => DigOres.Of(cell).Toughness,
            _ => 0, // Empty, Bedrock, Magma
        };

        /// <summary>Hard cells slow the drill (a hardened bit halves the slowdown).</summary>
        public static bool IsHard(DigCellType cell) => cell switch
        {
            DigCellType.Rock or DigCellType.Stone or DigCellType.Andesite or DigCellType.Diorite or DigCellType.Granite or DigCellType.Crystal or DigCellType.Gem or DigCellType.Cobalt or DigCellType.Emberite => true,
            _ => false,
        };

        public static bool IsCuttable(DigCellType cell) => Toughness(cell) > 0;

        /// <summary>The pickaxe's damage per bite on a cell of this toughness.</summary>
        public static int PickPowerOn(int toughness) => toughness >= VeryHardToughness ? PickPowerVeryHard : PickPower;

        /// <summary>Pickaxe bites to break a cell of this toughness.</summary>
        public static int PickBites(int toughness)
        {
            int power = PickPowerOn(toughness);
            return (toughness + power - 1) / power;
        }

        /// <summary>Damage one tool hit deals to <paramref name="cell"/>.</summary>
        public static int Power(DigCellType cell, bool drill, bool hardenedBit)
        {
            if (!drill) return PickPowerOn(Toughness(cell));
            if (!IsHard(cell)) return DrillPowerSoft;
            return hardenedBit ? DrillPowerHardBit : DrillPowerHard;
        }
    }
}
