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

        /// <summary>Tool strip (bottom left), the same in both HUDs: <see cref="DigHudLayoutC.Tools"/>.</summary>
        public static Rectangle Belt => DigHudLayoutC.Tools;
        /// <summary>Work-order prompt for the thing in reach (bottom centre; narrow enough that a five-tool belt still
        /// clears it at UI scale 1.3).</summary>
        public static readonly Rectangle Prompt = new Rectangle(450, 644, 380, 56);

        public static IReadOnlyList<Rectangle> All => new[] { IdTag, Satchel, Iron, Haul, WristShift, Ledger, Belt, Prompt };
    }
}

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>The run HUD (minimal, was "HUD C"): bare text in the corners, the tool strip bottom left (every tool
    /// with its key and state), a bare prompt bottom centre; the suit meter floats over the miner. The full plates
    /// (<see cref="DigHudLayout"/>) come back while the manifest (TAB) is open.</summary>
    public static class DigHudLayoutC
    {
        public static readonly Rectangle TopLeft = new Rectangle(16, 12, 300, 46);
        public static readonly Rectangle TopRight = new Rectangle(964, 12, 300, 46);
        /// <summary>Tool strip: one cell per tool (key prompt, icon, state), <see cref="ToolColumns"/> per row. As wide as
        /// fits left of the prompt at UI scale 1.3.</summary>
        public static readonly Rectangle Tools = new Rectangle(16, 624, 280, 80);
        public const int ToolColumns = 3, ToolGap = 4;

        /// <summary>The cell of tool <paramref name="index"/> (DigToolBelt order) inside <see cref="Tools"/>.</summary>
        public static Rectangle ToolCell(int index)
        {
            int rows = (DigToolBelt.Count + ToolColumns - 1) / ToolColumns;
            int w = (Tools.Width - (ToolColumns - 1) * ToolGap) / ToolColumns;
            int h = (Tools.Height - (rows - 1) * ToolGap) / rows;
            int col = index % ToolColumns, row = index / ToolColumns;
            return new Rectangle(Tools.X + col * (w + ToolGap), Tools.Y + row * (h + ToolGap), w, h);
        }
        public static readonly Rectangle Prompt = new Rectangle(450, 664, 380, 40);
        /// <summary>Suit meter over the miner's head (screen space, centred on the head).</summary>
        public const int MeterWidth = 60, MeterHeight = 8, MeterLift = 26;

        public static Rectangle MeterOver(Vector2 head) =>
            new Rectangle((int)head.X - MeterWidth / 2, (int)head.Y - MeterLift, MeterWidth, MeterHeight);

        public static IReadOnlyList<Rectangle> All => new[] { TopLeft, TopRight, Tools, Prompt };
    }

    /// <summary>Layout helpers.</summary>
    public static class DigHudLayouts
    {
        /// <summary>The free band between the run HUD's top and bottom elements at UI scale <paramref name="scale"/>.</summary>
        public static Rectangle SafeArea(float scale)
        {
            float top = 0f, bottom = 720f;
            foreach (var r in DigHudLayoutC.All)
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
