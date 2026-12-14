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

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>HUD B (diegetic): three helmet-visor pods along the top edge, the wrist device (tool belt) bottom left,
    /// the work-order prompt as an LCD tag bottom centre. Same rules as <see cref="DigHudLayout"/> (DigUiTests).</summary>
    public static class DigHudLayoutB
    {
        /// <summary>Left visor pod: suit meter, carried gold and iron.</summary>
        public static readonly Rectangle VisorLeft = new Rectangle(12, 8, 290, 56);
        /// <summary>Centre visor pod: depth, biome, bombs, level and the objective line.</summary>
        public static readonly Rectangle VisorCentre = new Rectangle(460, 6, 360, 72);
        /// <summary>Right visor pod: debt / quota / best, BANK and LOAD.</summary>
        public static readonly Rectangle VisorRight = new Rectangle(978, 8, 290, 56);
        /// <summary>Wrist device: tool name + fuel on the top line, the belt as LCD cells under it.</summary>
        public static readonly Rectangle Wrist = new Rectangle(12, 638, 280, 70);
        public static readonly Rectangle Prompt = new Rectangle(450, 654, 380, 48);
        public const int SlotSize = 40, SlotGap = 4;

        public static Rectangle Slot(int index)
        {
            int width = DigToolBelt.Count * SlotSize + (DigToolBelt.Count - 1) * SlotGap;
            int x0 = Wrist.X + (Wrist.Width - width) / 2;
            return new Rectangle(x0 + index * (SlotSize + SlotGap), Wrist.Bottom - SlotSize - 6, SlotSize, SlotSize - 2);
        }

        public static IReadOnlyList<Rectangle> All => new[] { VisorLeft, VisorCentre, VisorRight, Wrist, Prompt };
    }

    /// <summary>HUD C (minimal): bare text in the corners, the tool in hand bottom left (the whole belt peeks after a
    /// switch), a bare prompt bottom centre; the suit meter floats over the miner. The full HUD A plates come back
    /// while the manifest (TAB) is open.</summary>
    public static class DigHudLayoutC
    {
        public static readonly Rectangle TopLeft = new Rectangle(16, 12, 300, 46);
        public static readonly Rectangle TopRight = new Rectangle(964, 12, 300, 46);
        public static readonly Rectangle Tool = new Rectangle(16, 664, 280, 40);
        /// <summary>The whole belt while it peeks (same footprint as HUD A's belt).</summary>
        public static Rectangle BeltPeek => DigHudLayout.Belt;
        public static readonly Rectangle Prompt = new Rectangle(450, 664, 380, 40);
        /// <summary>Suit meter over the miner's head (screen space, centred on the head).</summary>
        public const int MeterWidth = 60, MeterHeight = 8, MeterLift = 26;

        public static Rectangle MeterOver(Vector2 head) =>
            new Rectangle((int)head.X - MeterWidth / 2, (int)head.Y - MeterLift, MeterWidth, MeterHeight);

        public static IReadOnlyList<Rectangle> All => new[] { TopLeft, TopRight, Tool, Prompt };
    }

    /// <summary>Per-variant helpers.</summary>
    public static class DigHudLayouts
    {
        public static IReadOnlyList<Rectangle> All(DigHudVariant variant) => variant switch
        {
            DigHudVariant.B => DigHudLayoutB.All,
            DigHudVariant.C => DigHudLayoutC.All,
            _ => DigHudLayout.All,
        };

        /// <summary>The free band between the variant's top and bottom elements at UI scale <paramref name="scale"/>.</summary>
        public static Rectangle SafeArea(DigHudVariant variant, float scale)
        {
            float top = 0f, bottom = 720f;
            foreach (var r in All(variant))
            {
                var s = ECS_Base.Mechanics.UI.Systems.UIScaling.HudRect(r, scale);
                if (r.Center.Y < 360) top = System.Math.Max(top, s.Y + s.Height);
                else bottom = System.Math.Min(bottom, s.Y);
            }
            int t = (int)System.MathF.Ceiling(top) + 8, b = (int)System.MathF.Floor(bottom) - 8;
            return new Rectangle(16, t, 1248, System.Math.Max(0, b - t));
        }
    }
}
