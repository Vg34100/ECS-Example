using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Where Dig's run HUD sits in the 1280x720 frame. Each element is pinned to its nearest corner/edge and scaled
    /// about it by the UI scale (UIScaling.HudMatrix), and the sizes are chosen so no two overlap and all stay on
    /// screen from 0.8 to 1.3 (DigLookTests).
    /// </summary>
    public static class DigHudLayout
    {
        /// <summary>Inmate ID tag + suit integrity pips (top left).</summary>
        public static readonly Rectangle IdTag = new Rectangle(16, 16, 280, 66);
        /// <summary>Satchel: carried gold / capacity (top left, under the tag).</summary>
        public static readonly Rectangle Satchel = new Rectangle(16, 90, 236, 38);
        /// <summary>Carried iron (MAIN only).</summary>
        public static readonly Rectangle Iron = new Rectangle(16, 134, 236, 38);
        /// <summary>Haul (shift only): what CLOCK OUT would bank now, and the HEAVY POCKETS load (under the iron plate).</summary>
        public static readonly Rectangle Haul = new Rectangle(16, 178, 236, 38);
        /// <summary>Wrist device: depth, biome, bombs, the mode line (top centre).</summary>
        public static readonly Rectangle Wrist = new Rectangle(460, 10, 360, 86);
        /// <summary>Wrist device in a shift: one more LCD line (depth + biome level / LEVEL n/9 / detours).</summary>
        public static readonly Rectangle WristShift = new Rectangle(460, 10, 360, 106);
        /// <summary>Debt ledger / quota / best (top right).</summary>
        public static readonly Rectangle Ledger = new Rectangle(984, 16, 280, 62);

        public const int BeltSlotSize = 40, BeltSlotGap = 4, BeltKeyMargin = 32, BeltHeader = 22;
        public static int BeltWidth(int tools) => BeltKeyMargin * 2 + tools * BeltSlotSize + (tools - 1) * BeltSlotGap;
        /// <summary>Tool belt (bottom left): a header row (name tag of the tool in hand, fuel gauge) over the slots.</summary>
        public static Rectangle Belt => new Rectangle(16, 632, BeltWidth(DigToolBelt.Count), 72);
        /// <summary>Drill fuel gauge: right end of the belt's header row, above the drill side of the belt.</summary>
        public static Rectangle FuelGauge
        {
            get
            {
                var belt = Belt;
                return new Rectangle(belt.Right - 104, belt.Y + 1, 100, BeltHeader - 2);
            }
        }
        /// <summary>Work-order prompt for the thing in reach (bottom centre; narrow enough that a five-tool belt still
        /// clears it at UI scale 1.3).</summary>
        public static readonly Rectangle Prompt = new Rectangle(450, 644, 380, 56);

        public static IReadOnlyList<Rectangle> All => new[] { IdTag, Satchel, Iron, Haul, WristShift, Ledger, Belt, Prompt };
    }
}
