using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Parts of the loadout layout, by entry index (the convention <see cref="Components.UISelectionMenuComponent.UseLoadoutLayout"/>
    /// already uses): three slots, five module cards, the shop, the launch button, the main stepper, the hero card, the corner
    /// button and the side stepper. <see cref="PanelDone"/> closes the run setup panel.
    /// </summary>
    public static class UILoadoutPart
    {
        public const int Slot0 = 0, Module0 = 3, ModuleCount = 5, Shop = 8, Launch = 9, Stepper = 10, Hero = 11, Corner = 12, SideStepper = 13, PanelDone = 14;
        public const int Count = 15;
    }

    /// <summary>
    /// Geometry of the Arcade menus picked on 2026-12-15 from the layout prototypes: the two-column loadout with its run setup
    /// panel, the results card buttons, the shop catalogue and the module inventory grid. Drawing lives in
    /// UIOverlayPanelSystem.ArcadeMenus.cs; hit-tests and navigation in game code use these rectangles. The Story loadout keeps
    /// <see cref="UIMenuGeometry"/>'s centred layout.
    /// </summary>
    public static class UIArcadeMenuGeometry
    {
        // ---------------- Loadout ----------------

        /// <summary>Height of a module chip (room for an icon, a name on up to two lines and its state).</summary>
        public const int ModuleChipHeight = 100;

        /// <summary>Text scale of a module chip's name (the smallest readable step, <c>UIOverlayPanelSystem.TextScale</c>'s floor).</summary>
        public const float ModuleNameScale = .68f;
        /// <summary>Vertical step between the two lines of a wrapped module name.</summary>
        public const int ModuleNameLineStep = 14;
        /// <summary>Room for a module name inside its chip.</summary>
        public static float ModuleNameWidth(Rectangle chip) => chip.Width - 10;

        /// <summary>
        /// A module name as it is drawn on its chip: one line when it fits, else greedy word wrap onto at most two lines (a
        /// name with more words than fit is joined onto the second line, which the drawer then fits). Words are never cut.
        /// </summary>
        public static string[] ModuleNameLines(string name, Func<string, float> measure, float width)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) return Array.Empty<string>();
            if (measure(name) <= width) return new[] { name };
            string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 1) return words;
            // Best split: the one whose longer line is the shortest (balanced lines).
            string[] best = null;
            float bestWidth = float.MaxValue;
            for (int split = 1; split < words.Length; split++)
            {
                string first = string.Join(' ', words, 0, split), second = string.Join(' ', words, split, words.Length - split);
                float widest = Math.Max(measure(first), measure(second));
                if (widest < bestWidth) { bestWidth = widest; best = new[] { first, second }; }
            }
            return best;
        }

        /// <summary>
        /// Rectangle of a loadout <paramref name="part"/>, or <see cref="Rectangle.Empty"/> when the part is not shown.
        /// Closed: two columns. Left: ship, run setup chip, launch, challenges. Right: the kit list, modules, a detail box.
        /// Open (<paramref name="panelOpen"/>): only the run setup panel's MODE, VOLTAGE and DONE.
        /// </summary>
        public static Rectangle Loadout(Rectangle b, int part, bool panelOpen)
        {
            int left = b.X + 70, right = b.X + 590;
            if (panelOpen)
            {
                var panel = LoadoutPanel(b);
                return part switch
                {
                    UILoadoutPart.SideStepper => new Rectangle(panel.X + 40, panel.Y + 84, panel.Width - 80, 64),
                    UILoadoutPart.Stepper => new Rectangle(panel.X + 40, panel.Y + 172, panel.Width - 80, 64),
                    UILoadoutPart.PanelDone => new Rectangle(panel.Center.X - 120, panel.Bottom - 70, 240, 46),
                    _ => Rectangle.Empty,
                };
            }
            if (part >= UILoadoutPart.Slot0 && part < UILoadoutPart.Module0) return new Rectangle(right, b.Y + 118 + part * 74, 620, 66);
            if (part >= UILoadoutPart.Module0 && part < UILoadoutPart.Shop) return new Rectangle(right + (part - UILoadoutPart.Module0) * 104, b.Y + 368, 96, ModuleChipHeight);
            return part switch
            {
                UILoadoutPart.Shop => new Rectangle(right + 520, b.Y + 368, 100, ModuleChipHeight),
                UILoadoutPart.Hero => new Rectangle(left, b.Y + 118, 470, 236),
                UILoadoutPart.SideStepper => new Rectangle(left, b.Y + 370, 470, 58),
                UILoadoutPart.Launch => new Rectangle(left, b.Y + 444, 470, 84),
                UILoadoutPart.Corner => new Rectangle(left, b.Y + 544, 470, 44),
                _ => Rectangle.Empty, // the VOLTAGE stepper lives in the run setup panel
            };
        }

        /// <summary>The run setup panel (MODE + VOLTAGE + DONE), drawn over the dimmed loadout.</summary>
        public static Rectangle LoadoutPanel(Rectangle b) => new Rectangle(b.Center.X - 300, b.Y + 170, 600, 330);
        /// <summary>The detail box under the modules (the focused entry's text).</summary>
        public static Rectangle LoadoutDetail(Rectangle b) => new Rectangle(b.X + 590, b.Y + 482, 620, 106);

        public static int FindLoadout(Rectangle b, bool panelOpen, Point point)
        {
            for (int part = 0; part < UILoadoutPart.Count; part++)
            {
                var rect = Loadout(b, part, panelOpen);
                if (rect != Rectangle.Empty && rect.Contains(point)) return part;
            }
            return -1;
        }

        // ---------------- Run complete (results) ----------------

        /// <summary>NEW RUN (0) / MAIN MENU (1), side by side under the score column.</summary>
        public static Rectangle RunCompleteButton(Rectangle b, int index) =>
            index == 0 ? new Rectangle(b.X + 640, 596, 360, 60) : new Rectangle(b.X + 1012, 596, 198, 60);

        // ---------------- Shop (catalogue) ----------------

        /// <summary>Shop module <paramref name="index"/> of <paramref name="count"/>: a two-column catalogue under the equipped sockets.</summary>
        public static Rectangle ShopItem(Rectangle b, int index, int count)
        {
            int rows = Math.Max(1, (count + 1) / 2);
            return new Rectangle(b.X + 70 + index / rows * 576, b.Y + 252 + index % rows * 74, 564, 66);
        }

        /// <summary>The shop's detail strip under the catalogue.</summary>
        public static Rectangle ShopDetail(Rectangle b) => new Rectangle(b.X + 70, b.Y + 556, 880, 74);

        /// <summary>Equipped socket <paramref name="slot"/> of <paramref name="slots"/> (display only).</summary>
        public static Rectangle ShopSocket(Rectangle b, int slot, int slots)
        {
            int width = (1140 - 10 * (slots - 1)) / Math.Max(1, slots);
            return new Rectangle(b.X + 70 + slot * (width + 10), b.Y + 136, width, 84);
        }

        // ---------------- Module inventory (grid) ----------------

        /// <summary>Inventory module <paramref name="index"/>: a 4-column grid of tiles left of the detail pane.</summary>
        public static Rectangle InventoryItem(Rectangle b, int index)
        {
            const int columns = 4, width = 168, height = 150, gap = 14;
            return new Rectangle(b.X + 70 + index % columns * (width + gap), b.Y + 136 + index / columns * (height + gap), width, height);
        }

        /// <summary>The inventory's detail pane on the right.</summary>
        public static Rectangle InventoryDetail(Rectangle b) => new Rectangle(b.X + 810, b.Y + 136, 400, 478);

        /// <summary>BACK on the shop and the inventory (bottom right).</summary>
        public static Rectangle ShopBack(Rectangle b) => UIMenuGeometry.BackButton(b);

        /// <summary>Module <paramref name="index"/> in the inventory grid (<paramref name="inventory"/>) or the shop catalogue.</summary>
        public static Rectangle ModuleItem(bool inventory, Rectangle b, int index, int count) =>
            inventory ? InventoryItem(b, index) : ShopItem(b, index, count);

        /// <summary>Module index under <paramref name="point"/>, 999 for BACK, or -1.</summary>
        public static int FindModule(bool inventory, Rectangle b, int count, Point point)
        {
            if (ShopBack(b).Contains(point)) return 999;
            for (int i = 0; i < count; i++) if (ModuleItem(inventory, b, i, count).Contains(point)) return i;
            return -1;
        }
    }
}
