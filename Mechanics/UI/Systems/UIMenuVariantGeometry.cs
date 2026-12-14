using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Parts of the loadout layout, by entry index (the convention <see cref="Components.UISelectionMenuComponent.UseLoadoutLayout"/>
    /// already uses): three slots, five module cards, the shop, the launch button, the main stepper, the hero card, the corner
    /// button and the side stepper. <see cref="PanelDone"/> exists only in variant A (closes its run setup panel).
    /// </summary>
    public static class UILoadoutPart
    {
        public const int Slot0 = 0, Module0 = 3, ModuleCount = 5, Shop = 8, Launch = 9, Stepper = 10, Hero = 11, Corner = 12, SideStepper = 13, PanelDone = 14;
        public const int Count = 15;
    }

    /// <summary>
    /// Layout variants (prototypes, 2026-12-14) of three full-screen layouts: the loadout, the run complete (results) card and
    /// the shop / inventory. Variant 0 is the standard layout (<see cref="UIMenuGeometry"/>); 1-3 are A-C. Drawing lives in
    /// UIOverlayPanelSystem.Variants.cs, hit-tests and navigation in game code use these rectangles. Delete the losing variants
    /// here and there once one is picked.
    /// </summary>
    public static class UIMenuVariantGeometry
    {
        public const int VariantCount = 4;
        public static string Letter(int variant) => variant <= 0 ? "STANDARD" : ((char)('A' + variant - 1)).ToString();

        // ---------------- Loadout ----------------

        /// <summary>Loadout B: which step column (0 RUN, 1 SHIP, 2 KIT) a part belongs to; -1 for the launch button.</summary>
        public static int LoadoutStepOf(int part) => part switch
        {
            UILoadoutPart.SideStepper or UILoadoutPart.Stepper or UILoadoutPart.Corner => 0,
            UILoadoutPart.Hero => 1,
            UILoadoutPart.Launch or UILoadoutPart.PanelDone => -1,
            _ => 2,
        };

        /// <summary>
        /// Rectangle of a loadout <paramref name="part"/> in variant <paramref name="variant"/> (1-3), or <see cref="Rectangle.Empty"/>
        /// when the part is not shown. <paramref name="state"/>: variant A, 1 = run setup panel open; variant B, the expanded step.
        /// </summary>
        public static Rectangle Loadout(int variant, Rectangle b, int part, int state) => variant switch
        {
            1 => LoadoutA(b, part, state == 1),
            2 => LoadoutB(b, part, Math.Clamp(state, 0, 2)),
            3 => LoadoutC(b, part),
            _ => Rectangle.Empty,
        };

        /// <summary>Variant A: two columns. Left: ship, run setup chip, launch, challenges. Right: the kit list, modules, a detail box.</summary>
        private static Rectangle LoadoutA(Rectangle b, int part, bool panelOpen)
        {
            int left = b.X + 70, right = b.X + 590;
            if (panelOpen)
            {
                var panel = LoadoutAPanel(b);
                return part switch
                {
                    UILoadoutPart.SideStepper => new Rectangle(panel.X + 40, panel.Y + 84, panel.Width - 80, 64),
                    UILoadoutPart.Stepper => new Rectangle(panel.X + 40, panel.Y + 172, panel.Width - 80, 64),
                    UILoadoutPart.PanelDone => new Rectangle(panel.Center.X - 120, panel.Bottom - 70, 240, 46),
                    _ => Rectangle.Empty,
                };
            }
            if (part >= UILoadoutPart.Slot0 && part < UILoadoutPart.Module0) return new Rectangle(right, b.Y + 118 + part * 74, 620, 66);
            if (part >= UILoadoutPart.Module0 && part < UILoadoutPart.Shop) return new Rectangle(right + (part - UILoadoutPart.Module0) * 104, b.Y + 372, 96, 92);
            return part switch
            {
                UILoadoutPart.Shop => new Rectangle(right + 520, b.Y + 372, 100, 92),
                UILoadoutPart.Hero => new Rectangle(left, b.Y + 118, 470, 236),
                UILoadoutPart.SideStepper => new Rectangle(left, b.Y + 370, 470, 58),
                UILoadoutPart.Launch => new Rectangle(left, b.Y + 444, 470, 84),
                UILoadoutPart.Corner => new Rectangle(left, b.Y + 544, 470, 44),
                _ => Rectangle.Empty, // the VOLTAGE stepper lives in the run setup panel
            };
        }

        /// <summary>Variant A's run setup panel (MODE + VOLTAGE + DONE), drawn over the dimmed loadout.</summary>
        public static Rectangle LoadoutAPanel(Rectangle b) => new Rectangle(b.Center.X - 300, b.Y + 170, 600, 330);
        /// <summary>Variant A: the detail box under the modules (the focused entry's text).</summary>
        public static Rectangle LoadoutADetail(Rectangle b) => new Rectangle(b.X + 590, b.Y + 480, 620, 108);

        /// <summary>Variant B: three step columns (the focused one wide, the others a summary) and a launch bar.</summary>
        public static Rectangle LoadoutBColumn(Rectangle b, int step, int expanded)
        {
            const int top = 120, height = 440, gap = 16, wide = 620;
            int narrow = (1140 - wide - gap * 2) / 2;
            int x = b.X + 70;
            for (int s = 0; s < step; s++) x += (s == expanded ? wide : narrow) + gap;
            return new Rectangle(x, b.Y + top, step == expanded ? wide : narrow, height);
        }

        private static Rectangle LoadoutB(Rectangle b, int part, int expanded)
        {
            if (part == UILoadoutPart.Launch) return new Rectangle(b.X + 760, b.Y + 586, 450, 64);
            if (part == UILoadoutPart.PanelDone) return Rectangle.Empty;
            int step = LoadoutStepOf(part);
            var column = LoadoutBColumn(b, step, expanded);
            var body = new Rectangle(column.X + 14, column.Y + 54, column.Width - 28, column.Height - 68);
            if (step != expanded)
            {
                // A collapsed step is one summary card: it stands for its first part.
                int first = step == 0 ? UILoadoutPart.SideStepper : step == 1 ? UILoadoutPart.Hero : UILoadoutPart.Slot0;
                return part == first ? body : Rectangle.Empty;
            }
            switch (step)
            {
                case 0:
                    return part switch
                    {
                        UILoadoutPart.SideStepper => new Rectangle(body.X, body.Y, body.Width, 66),
                        UILoadoutPart.Stepper => new Rectangle(body.X, body.Y + 168, body.Width, 66),
                        _ => new Rectangle(body.X, body.Bottom - 56, body.Width, 56), // corner (challenges)
                    };
                case 1:
                    return body;
                default:
                    if (part < UILoadoutPart.Module0) return new Rectangle(body.X, body.Y + part * 72, body.Width, 64);
                    int gapX = 8, chips = UILoadoutPart.ModuleCount + 1, width = (body.Width - gapX * (chips - 1)) / chips;
                    int index = part == UILoadoutPart.Shop ? UILoadoutPart.ModuleCount : part - UILoadoutPart.Module0;
                    return new Rectangle(body.X + index * (width + gapX), body.Y + 236, width, 96);
            }
        }

        /// <summary>Variant C: one row of four tall cards (ship + kit), a module strip, a focus panel, then a slim run bar.</summary>
        private static Rectangle LoadoutC(Rectangle b, int part)
        {
            int x = b.X + 70;
            if (part == UILoadoutPart.Hero) return new Rectangle(x, b.Y + 110, 270, 236);
            if (part >= UILoadoutPart.Slot0 && part < UILoadoutPart.Module0) return new Rectangle(x + (part + 1) * 290, b.Y + 110, 270, 236);
            if (part >= UILoadoutPart.Module0 && part <= UILoadoutPart.Shop)
            {
                int index = part - UILoadoutPart.Module0, width = (1140 - 8 * 5) / 6;
                return new Rectangle(x + index * (width + 8), b.Y + 362, width, 58);
            }
            return part switch
            {
                UILoadoutPart.SideStepper => new Rectangle(x, b.Y + 560, 330, 62),
                UILoadoutPart.Stepper => new Rectangle(x + 342, b.Y + 560, 250, 62),
                UILoadoutPart.Corner => new Rectangle(x + 604, b.Y + 560, 150, 62),
                UILoadoutPart.Launch => new Rectangle(x + 766, b.Y + 560, 374, 62),
                _ => Rectangle.Empty,
            };
        }

        /// <summary>Variant C: the focus panel (the selected entry's name and text).</summary>
        public static Rectangle LoadoutCFocus(Rectangle b) => new Rectangle(b.X + 70, b.Y + 436, 1140, 108);

        public static int FindLoadout(int variant, Rectangle b, int state, Point point)
        {
            for (int part = 0; part < UILoadoutPart.Count; part++)
            {
                var rect = Loadout(variant, b, part, state);
                if (rect != Rectangle.Empty && rect.Contains(point)) return part;
            }
            return -1;
        }

        // ---------------- Run complete (results) ----------------

        /// <summary>NEW RUN (0) / MAIN MENU (1) in variant <paramref name="variant"/> (0 = the standard card).</summary>
        public static Rectangle RunCompleteButton(int variant, Rectangle b, int index) => variant switch
        {
            1 => index == 0 ? new Rectangle(b.Center.X - 220, 548, 440, 64) : new Rectangle(b.Center.X - 110, 626, 220, 36),
            2 => index == 0 ? new Rectangle(b.X + 640, 596, 360, 60) : new Rectangle(b.X + 1012, 596, 198, 60),
            3 => index == 0 ? new Rectangle(b.Center.X - 300, 400, 600, 104) : new Rectangle(b.Center.X - 110, 524, 220, 36),
            _ => UIMenuGeometry.RunCompleteButton(b, index),
        };

        // ---------------- Shop / inventory ----------------

        /// <summary>Module <paramref name="index"/> of <paramref name="count"/> in shop variant <paramref name="variant"/> (1-3).</summary>
        public static Rectangle ShopItem(int variant, Rectangle b, int index, int count)
        {
            switch (variant)
            {
                case 1: // grid + detail pane
                {
                    const int columns = 4, width = 168, height = 150, gap = 14;
                    return new Rectangle(b.X + 70 + index % columns * (width + gap), b.Y + 136 + index / columns * (height + gap), width, height);
                }
                case 2: // equipped sockets on top, a two-column catalogue
                {
                    int rows = Math.Max(1, (count + 1) / 2);
                    return new Rectangle(b.X + 70 + index / rows * 576, b.Y + 252 + index % rows * 74, 564, 66);
                }
                case 3: // one rank ladder per module
                {
                    int width = (1140 - 10 * (count - 1)) / Math.Max(1, count);
                    return new Rectangle(b.X + 70 + index * (width + 10), b.Y + 128, width, 384);
                }
                default:
                    return Rectangle.Empty;
            }
        }

        /// <summary>Variant A's detail pane; variants B and C use a strip under the catalogue.</summary>
        public static Rectangle ShopDetail(int variant, Rectangle b) => variant switch
        {
            1 => new Rectangle(b.X + 810, b.Y + 136, 400, 478),
            2 => new Rectangle(b.X + 70, b.Y + 556, 880, 74),
            _ => new Rectangle(b.X + 70, b.Y + 526, 880, 88),
        };

        /// <summary>Variant B: equipped socket <paramref name="slot"/> of <paramref name="slots"/> (display only).</summary>
        public static Rectangle ShopSocket(Rectangle b, int slot, int slots)
        {
            int width = (1140 - 10 * (slots - 1)) / Math.Max(1, slots);
            return new Rectangle(b.X + 70 + slot * (width + 10), b.Y + 136, width, 84);
        }

        /// <summary>BACK on every shop variant (bottom right, like the standard shop).</summary>
        public static Rectangle ShopBack(Rectangle b) => UIMenuGeometry.BackButton(b);

        /// <summary>Module index under <paramref name="point"/>, 999 for BACK, or -1.</summary>
        public static int FindShop(int variant, Rectangle b, int count, Point point)
        {
            if (ShopBack(b).Contains(point)) return 999;
            for (int i = 0; i < count; i++) if (ShopItem(variant, b, i, count).Contains(point)) return i;
            return -1;
        }
    }
}
