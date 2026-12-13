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
        /// <summary>Wrist device: depth, biome, bombs, the mode line (top centre).</summary>
        public static readonly Rectangle Wrist = new Rectangle(460, 10, 360, 86);
        /// <summary>Debt ledger / quota / best (top right).</summary>
        public static readonly Rectangle Ledger = new Rectangle(984, 16, 280, 62);
        /// <summary>Tool belt (bottom left).</summary>
        public static readonly Rectangle Belt = new Rectangle(16, 632, 252, 72);
        /// <summary>Work-order prompt for the thing in reach (bottom centre).</summary>
        public static readonly Rectangle Prompt = new Rectangle(420, 644, 440, 56);

        public static IReadOnlyList<Rectangle> All => new[] { IdTag, Satchel, Iron, Wrist, Ledger, Belt, Prompt };
    }
}
