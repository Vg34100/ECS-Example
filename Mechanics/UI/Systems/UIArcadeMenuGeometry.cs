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
        /// <summary>Module chips after the first <see cref="ModuleCount"/> (parts 3-7) continue from here (2026-12-16: every owned module shows).</summary>
        public const int MoreModules0 = 15;
        /// <summary>Most module chips the loadout can show.</summary>
        public const int MaxModules = 25;
        public const int Count = MoreModules0 + MaxModules - ModuleCount;

        /// <summary>The part of module chip <paramref name="chip"/> (0-based, in display order).</summary>
        public static int ModuleChip(int chip) => chip < ModuleCount ? Module0 + chip : MoreModules0 + chip - ModuleCount;

        /// <summary>The module chip a part is (0-based), or -1 when it is not a module chip.</summary>
        public static int ChipOf(int part) =>
            part >= Module0 && part < Module0 + ModuleCount ? part - Module0 :
            part >= MoreModules0 && part < Count ? ModuleCount + part - MoreModules0 : -1;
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

        /// <summary>As <see cref="Loadout(Rectangle, int, bool, int)"/> with a full first row of module chips.</summary>
        public static Rectangle Loadout(Rectangle b, int part, bool panelOpen) => Loadout(b, part, panelOpen, UILoadoutPart.ModuleCount);

        /// <summary>Module chips per row on the loadout.</summary>
        public const int ModuleColumns = 5;
        /// <summary>Room the module grid has (the chips shrink to fit more rows), and the gap between chips.</summary>
        public const int ModuleGridTop = 324, ModuleGridHeight = 258, ModuleGap = 6, ModuleColumnStep = 104;

        /// <summary>Height of each module chip when <paramref name="moduleCount"/> chips show (100 for one or two rows).</summary>
        public static int ModuleChipHeightFor(int moduleCount)
        {
            int rows = Math.Max(1, (Math.Max(1, moduleCount) + ModuleColumns - 1) / ModuleColumns);
            return Math.Min(ModuleChipHeight, (ModuleGridHeight - (rows - 1) * ModuleGap) / rows);
        }

        /// <summary>
        /// Rectangle of a loadout <paramref name="part"/>, or <see cref="Rectangle.Empty"/> when the part is not shown.
        /// Closed: two columns. Left: ship, run setup chip, launch, challenges. Right: the kit list, a grid of
        /// <paramref name="moduleCount"/> module chips (five per row, shorter chips for more rows), a detail box.
        /// Open (<paramref name="panelOpen"/>): only the run setup panel's MODE, VOLTAGE and DONE.
        /// </summary>
        public static Rectangle Loadout(Rectangle b, int part, bool panelOpen, int moduleCount)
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
            if (part >= UILoadoutPart.Slot0 && part < UILoadoutPart.Module0) return new Rectangle(right, b.Y + 118 + part * 62, 620, 56);
            int chip = UILoadoutPart.ChipOf(part);
            if (chip >= 0)
            {
                if (chip >= Math.Min(moduleCount, UILoadoutPart.MaxModules)) return Rectangle.Empty;
                int height = ModuleChipHeightFor(moduleCount);
                return new Rectangle(right + chip % ModuleColumns * ModuleColumnStep, b.Y + ModuleGridTop + chip / ModuleColumns * (height + ModuleGap), 96, height);
            }
            return part switch
            {
                UILoadoutPart.Shop => new Rectangle(right + 520, b.Y + ModuleGridTop, 100, ModuleChipHeight),
                UILoadoutPart.Hero => new Rectangle(left, b.Y + 118, 470, 236),
                UILoadoutPart.SideStepper => new Rectangle(left, b.Y + 370, 470, 58),
                UILoadoutPart.Launch => new Rectangle(left, b.Y + 444, 470, 84),
                UILoadoutPart.Corner => new Rectangle(left, b.Y + 544, 470, 44),
                _ => Rectangle.Empty, // the VOLTAGE stepper lives in the run setup panel
            };
        }

        /// <summary>The run setup panel (MODE + VOLTAGE + DONE), drawn over the dimmed loadout.</summary>
        public static Rectangle LoadoutPanel(Rectangle b) => new Rectangle(b.Center.X - 300, b.Y + 170, 600, 330);
        /// <summary>The detail box under the modules (the focused entry's name and one or two lines).</summary>
        public static Rectangle LoadoutDetail(Rectangle b) => new Rectangle(b.X + 590, b.Y + 592, 620, 70);

        public static int FindLoadout(Rectangle b, bool panelOpen, Point point) => FindLoadout(b, panelOpen, point, UILoadoutPart.ModuleCount);

        public static int FindLoadout(Rectangle b, bool panelOpen, Point point, int moduleCount)
        {
            for (int part = 0; part < UILoadoutPart.Count; part++)
            {
                var rect = Loadout(b, part, panelOpen, moduleCount);
                if (rect != Rectangle.Empty && rect.Contains(point)) return part;
            }
            return -1;
        }

        // ---------------- Run complete (results) ----------------

        /// <summary>NEW RUN (0) / MAIN MENU (1), side by side under the score column.</summary>
        public static Rectangle RunCompleteButton(Rectangle b, int index) =>
            index == 0 ? new Rectangle(b.X + 640, 596, 360, 60) : new Rectangle(b.X + 1012, 596, 198, 60);

        // ---------------- Shop (catalogue) ----------------

        /// <summary>Where the shop catalogue goes (under the equipped strip, above the detail strip).</summary>
        public const int ShopCatalogueTop = 200, ShopCatalogueHeight = 348;

        /// <summary>Catalogue columns: two for up to ten modules, three beyond.</summary>
        public static int ShopColumns(int count) => count > 10 ? 3 : 2;

        /// <summary>
        /// Shop module <paramref name="index"/> of <paramref name="count"/>: a catalogue (two columns, three past ten modules;
        /// filled column by column) under the equipped strip. Rows shrink to fit (66 px at most).
        /// </summary>
        public static Rectangle ShopItem(Rectangle b, int index, int count)
        {
            const int gapX = 12, gapY = 8;
            int columns = ShopColumns(count);
            int rows = Math.Max(1, (count + columns - 1) / columns);
            int width = (1140 - (columns - 1) * gapX) / columns;
            int height = Math.Min(66, (ShopCatalogueHeight - (rows - 1) * gapY) / rows);
            return new Rectangle(b.X + 70 + index / rows * (width + gapX), b.Y + ShopCatalogueTop + index % rows * (height + gapY), width, height);
        }

        /// <summary>The shop's detail strip under the catalogue.</summary>
        public static Rectangle ShopDetail(Rectangle b) => new Rectangle(b.X + 70, b.Y + 556, 880, 74);

        /// <summary>
        /// Equipped socket <paramref name="slot"/> of <paramref name="slots"/> (display only): a strip under the title, as many
        /// sockets as modules; narrow sockets (under <see cref="ShopSocketNamedWidth"/>) show the icon only.
        /// </summary>
        public static Rectangle ShopSocket(Rectangle b, int slot, int slots)
        {
            int width = Math.Min(140, (1140 - 8 * (slots - 1)) / Math.Max(1, slots));
            return new Rectangle(b.X + 70 + slot * (width + 8), b.Y + 132, width, 46);
        }

        /// <summary>Sockets at least this wide also write the module's name.</summary>
        public const int ShopSocketNamedWidth = 100;

        // ---------------- Module inventory (grid) ----------------

        /// <summary>The inventory grid's room (left of the detail pane).</summary>
        public const int InventoryGridHeight = 478;

        /// <summary>Inventory grid columns: four for up to eight modules, five beyond.</summary>
        public static int InventoryColumns(int count) => count > 8 ? 5 : 4;

        /// <summary>
        /// Inventory module <paramref name="index"/> of <paramref name="count"/>: a grid of tiles left of the detail pane (4 x 2
        /// of 168 x 150 for up to eight modules; five columns of shorter tiles beyond).
        /// </summary>
        public static Rectangle InventoryItem(Rectangle b, int index, int count = 8)
        {
            int columns = InventoryColumns(count);
            int gap = columns == 4 ? 14 : 10;
            int width = columns == 4 ? 168 : (726 - gap * (columns - 1)) / columns;
            int rows = Math.Max(1, (count + columns - 1) / columns);
            int height = Math.Min(150, (InventoryGridHeight - gap * (rows - 1)) / rows);
            return new Rectangle(b.X + 70 + index % columns * (width + gap), b.Y + 136 + index / columns * (height + gap), width, height);
        }

        /// <summary>The inventory's detail pane on the right.</summary>
        public static Rectangle InventoryDetail(Rectangle b) => new Rectangle(b.X + 810, b.Y + 136, 400, 478);

        /// <summary>BACK on the shop and the inventory (bottom right).</summary>
        public static Rectangle ShopBack(Rectangle b) => UIMenuGeometry.BackButton(b);

        /// <summary>Module <paramref name="index"/> in the inventory grid (<paramref name="inventory"/>) or the shop catalogue.</summary>
        public static Rectangle ModuleItem(bool inventory, Rectangle b, int index, int count) =>
            inventory ? InventoryItem(b, index, count) : ShopItem(b, index, count);

        /// <summary>Module index under <paramref name="point"/>, 999 for BACK, or -1.</summary>
        public static int FindModule(bool inventory, Rectangle b, int count, Point point)
        {
            if (ShopBack(b).Contains(point)) return 999;
            for (int i = 0; i < count; i++) if (ModuleItem(inventory, b, i, count).Contains(point)) return i;
            return -1;
        }
    }
}
