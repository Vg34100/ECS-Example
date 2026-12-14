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
        public const int DrillPowerSoft = 3;
        public const int DrillPowerHard = 1;
        public const int DrillPowerHardBit = 2;

        //                         pick bites   drill ticks (soft/hard, hard with bit) at 0.05 s
        // Dirt, Gold       4      1            2
        // Iron             8      2            3 (soft)
        // Rock             8      2            8 / 4
        // Stone, Andesite  12     2            12 / 6
        // Diorite, Crystal 14     3            14 / 7
        // Granite          16     3            16 / 8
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

        /// <summary>Damage one tool hit deals to <paramref name="cell"/>.</summary>
        public static int Power(DigCellType cell, bool drill, bool hardenedBit)
        {
            if (!drill) return PickPower;
            if (!IsHard(cell)) return DrillPowerSoft;
            return hardenedBit ? DrillPowerHardBit : DrillPowerHard;
        }
    }
}
