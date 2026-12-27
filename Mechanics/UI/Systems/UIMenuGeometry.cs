using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Layout rectangles shared by <see cref="UIOverlayPanelSystem"/> (drawing) and game code (pointer hit-tests),
    /// in menu layout pixels (map the pointer with <see cref="UIScaling.MenuPointer(Point)"/> first).
    /// </summary>
    public static partial class UIMenuGeometry
    {
        // HUD objective panel (UIObjectivePanelComponent): header row, wrapped title, then fixed-height progress lines.
        public const int ObjectiveItemHeight = 24;

        public static int ObjectivePanelHeight(int titleLines, int items, float titleLineHeight = 17f) =>
            26 + (int)MathF.Ceiling(System.Math.Max(1, titleLines) * titleLineHeight) + 4 + items * ObjectiveItemHeight + 6;

        /// <summary>A row of the plain list layout (no layout flag, no grid).</summary>
        public static Rectangle ListRow(Rectangle bounds, int index) => new Rectangle(bounds.X + 12, bounds.Y + 38 + index * 26, bounds.Width - 24, 22);

        public static int FindListRow(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (ListRow(bounds, i).Contains(point)) return i;
            return -1;
        }

        /// <summary>Card <paramref name="index"/> of a <paramref name="columns"/>-wide grid filling <paramref name="bounds"/> under a title row.</summary>
        public static Rectangle GridCard(Rectangle bounds, int index, int count, int columns)
        {
            columns = System.Math.Max(1, columns);
            const int gap = 10;
            int rows = System.Math.Max(1, (count + columns - 1) / columns);
            int cardWidth = (bounds.Width - 28 - gap * (columns - 1)) / columns;
            int cardHeight = System.Math.Max(48, (bounds.Height - 70 - gap * (rows - 1)) / rows);
            return new Rectangle(bounds.X + 14 + index % columns * (cardWidth + gap), bounds.Y + 42 + index / columns * (cardHeight + gap), cardWidth, cardHeight);
        }

        /// <summary>Lines of text <paramref name="lineHeight"/> tall (3 px apart) that fit in <paramref name="height"/>.</summary>
        public static int LinesThatFit(float height, float lineHeight) => System.Math.Max(0, (int)((height + 3f) / (lineHeight + 3f)));

        public static int FindGridCard(Rectangle bounds, int count, int columns, Point point)
        {
            for (int i = 0; i < count; i++) if (GridCard(bounds, i, count, columns).Contains(point)) return i;
            return -1;
        }

        /// <summary>
        /// Sandbox tools panel: below the wave/score row and above the HUD cards even at the biggest UI scale (the HUD grows
        /// about the bottom edge: the cards' top is y 569 at 1.3; the menu never grows).
        /// </summary>
        public static readonly Rectangle SandboxPanel = new Rectangle(160, 60, 960, 500);
        /// <summary>Columns of the sandbox ENEMIES AND BOSSES grid (all roles and bosses fit without scrolling).</summary>
        public const int SandboxSpawnColumns = 6;
        /// <summary>Columns of the sandbox weapon / ability grids (13 cards: three rows tall enough for the descriptions).</summary>
        public const int SandboxLoadoutColumns = 5;

        /// <summary>Chips of a status tag row from <paramref name="origin"/>: left to right, 6 px apart, wrapping to a new line
        /// (24 px down) past <paramref name="maxWidth"/> so the row never reaches into the HUD beside it.</summary>
        public static Rectangle[] StatusTags(Vector2 origin, string[] labels, System.Func<string, float> measure, float maxWidth)
        {
            var boxes = new Rectangle[labels?.Length ?? 0];
            float x = origin.X, y = origin.Y;
            for (int i = 0; i < boxes.Length; i++)
            {
                int width = (int)measure(labels[i]) + 16;
                if (x > origin.X && x + width > origin.X + maxWidth) { x = origin.X; y += 24; }
                boxes[i] = new Rectangle((int)x, (int)y, width, 20);
                x += width + 6;
            }
            return boxes;
        }

        // Unit printer: a 3-column card grid that scrolls by rows once a tab has more than PrinterVisibleRows rows.
        public const int PrinterColumns = 3, PrinterVisibleRows = 4;

        /// <summary>Card <paramref name="index"/> with <paramref name="firstRow"/> scrolled to the top (may lie outside the visible rows).</summary>
        public static Rectangle PrinterCard(Rectangle bounds, int index, int firstRow) =>
            new Rectangle(bounds.X + 70 + index % PrinterColumns * 177, bounds.Y + 132 + (index / PrinterColumns - firstRow) * 107, 165, 95);

        public static bool PrinterCardVisible(int index, int firstRow)
        {
            int row = index / PrinterColumns - firstRow;
            return index >= 0 && row >= 0 && row < PrinterVisibleRows;
        }

        /// <summary>The top row to show so <paramref name="selected"/> stays visible, moving as little as possible from <paramref name="firstRow"/>.</summary>
        public static int PrinterFirstRow(int selected, int count, int firstRow)
        {
            int rows = (count + PrinterColumns - 1) / PrinterColumns;
            int maxFirst = System.Math.Max(0, rows - PrinterVisibleRows);
            firstRow = System.Math.Clamp(firstRow, 0, maxFirst);
            if (selected < 0 || selected >= count) return firstRow;
            int row = selected / PrinterColumns;
            if (row < firstRow) firstRow = row;
            else if (row >= firstRow + PrinterVisibleRows) firstRow = row - PrinterVisibleRows + 1;
            return System.Math.Clamp(firstRow, 0, maxFirst);
        }

        public static int FindPrinterCard(Rectangle bounds, int count, int firstRow, Point point)
        {
            for (int i = 0; i < count; i++)
                if (PrinterCardVisible(i, firstRow) && PrinterCard(bounds, i, firstRow).Contains(point)) return i;
            return -1;
        }

        // Key bindings table: one row per action, two slot cells per row, then a reset button.
        public const int BindingsTop = 118, BindingsRowHeight = 44;

        public static Rectangle BindingRow(Rectangle bounds, int row) =>
            new Rectangle(bounds.Center.X - 400, bounds.Y + BindingsTop + row * BindingsRowHeight, 800, BindingsRowHeight - 6);

        public static Rectangle BindingSlot(Rectangle bounds, int row, int slot)
        {
            var line = BindingRow(bounds, row);
            return new Rectangle(line.X + 330 + slot * 236, line.Y + 3, 224, line.Height - 6);
        }

        public static Rectangle BindingReset(Rectangle bounds, int rows) =>
            new Rectangle(bounds.Center.X - 160, bounds.Y + BindingsTop + rows * BindingsRowHeight + 12, 320, 40);

        /// <summary>Slot index (row * slots + slot), rows * slots for the reset button, or -1.</summary>
        public static int FindBinding(Rectangle bounds, int rows, int slotsPerRow, Point point)
        {
            for (int row = 0; row < rows; row++)
                for (int slot = 0; slot < slotsPerRow; slot++)
                    if (BindingSlot(bounds, row, slot).Contains(point)) return row * slotsPerRow + slot;
            return BindingReset(bounds, rows).Contains(point) ? rows * slotsPerRow : -1;
        }

        // Settings panel: section headings, then rows with a label on the left and a value widget on the right.
        public const int SettingsTop = 70, SettingsRowHeight = 28, SettingsSectionHeight = 24, SettingsWidth = 760;

        private static bool HasSection(string[] sections, int index) =>
            sections != null && index < sections.Length && !string.IsNullOrEmpty(sections[index]);

        /// <summary>Panels with more rows than this (by their sections array) use the compact spacing so they still fit 720 px.</summary>
        public const int SettingsCompactAfter = 15, SettingsCompactRowHeight = 26, SettingsCompactSectionHeight = 18;

        private static bool IsCompact(string[] sections) => sections != null && sections.Length > SettingsCompactAfter;

        /// <summary>Row pitch of a settings panel (compact for long panels).</summary>
        public static int SettingsRowPitch(string[] sections) => IsCompact(sections) ? SettingsCompactRowHeight : SettingsRowHeight;

        /// <summary>Section heading height of a settings panel (compact for long panels).</summary>
        public static int SettingsSectionPitch(string[] sections) => IsCompact(sections) ? SettingsCompactSectionHeight : SettingsSectionHeight;

        public static Rectangle SettingsRow(Rectangle bounds, string[] sections, int index)
        {
            int headings = 0;
            for (int i = 0; i <= index; i++) if (HasSection(sections, i)) headings++;
            int pitch = SettingsRowPitch(sections);
            return new Rectangle(bounds.Center.X - SettingsWidth / 2, bounds.Y + SettingsTop + index * pitch + headings * SettingsSectionPitch(sections),
                SettingsWidth, pitch - 5);
        }

        /// <summary>The heading strip above a row (only meaningful when the row starts a section).</summary>
        public static Rectangle SettingsSection(Rectangle bounds, string[] sections, int index)
        {
            var row = SettingsRow(bounds, sections, index);
            int height = SettingsSectionPitch(sections);
            return new Rectangle(row.X, row.Y - height, row.Width, height);
        }

        /// <summary>Right-hand value area of a row.</summary>
        public static Rectangle SettingsControl(Rectangle row) => new Rectangle(row.Right - 318, row.Y + 4, 300, row.Height - 8);

        /// <summary>The ten-segment bar of a slider row (value text sits to its right).</summary>
        public static Rectangle SettingsSliderTrack(Rectangle row)
        {
            var control = SettingsControl(row);
            return new Rectangle(control.X, control.Center.Y - 6, control.Width - 70, 12);
        }

        /// <summary>Slider step 0..10 under a pointer x (the left edge of the bar is 0).</summary>
        public static int SettingsSliderStep(Rectangle track, Point point)
        {
            float t = (point.X - track.X) / (float)System.Math.Max(1, track.Width);
            return System.Math.Clamp((int)System.MathF.Ceiling(t * 10f - .25f), 0, 10);
        }

        /// <summary>Left / right arrow buttons of a choice row.</summary>
        public static Rectangle SettingsArrow(Rectangle row, int direction)
        {
            var control = SettingsControl(row);
            return direction < 0 ? new Rectangle(control.X, control.Y, 30, control.Height) : new Rectangle(control.Right - 30, control.Y, 30, control.Height);
        }

        public static Rectangle SettingsDescription(Rectangle bounds, string[] sections, int count)
        {
            var last = SettingsRow(bounds, sections, System.Math.Max(0, count - 1));
            return new Rectangle(last.X, last.Bottom + 16, last.Width, 46);
        }

        public static int FindSettingsRow(Rectangle bounds, string[] sections, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (SettingsRow(bounds, sections, i).Contains(point)) return i;
            return -1;
        }

        // ---------------- Full-screen menu layouts (drawn by UIOverlayPanelSystem, hit-tested by game code) ----------------

        /// <summary>Home screen entries 0..4 (same size each; the selection is a panel, not a bigger font).</summary>
        public static Rectangle HomeEntry(Rectangle bounds, int index) => new Rectangle(bounds.Center.X - 220, bounds.Y + 232 + index * 58, 440, 48);
        public static Rectangle HomeSandbox(Rectangle bounds) => new Rectangle(bounds.Right - 185, bounds.Bottom - 80, 150, 55);
        /// <summary>Home: the second corner button (bottom left, mirroring <see cref="HomeSandbox"/>), e.g. RECORDS.</summary>
        public static Rectangle HomeRecords(Rectangle bounds) => new Rectangle(bounds.X + 35, bounds.Bottom - 80, 150, 55);

        /// <summary>Loadout: the hero card above the slots (the ship), where the player preview used to sit.</summary>
        public static Rectangle LoadoutHero(Rectangle bounds) => new Rectangle(bounds.Center.X - 190, bounds.Y + 122, 380, 128);
        /// <summary>Loadout: the three equipped slots.</summary>
        public static Rectangle LoadoutSlot(Rectangle bounds, int index) => new Rectangle(bounds.Center.X - 433 + index * 298, bounds.Y + 270, 270, 112);
        /// <summary>Story loadout: Firmware Updater (0) and Unit Printer (1).</summary>
        public static Rectangle LoadoutStoryButton(Rectangle bounds, int index) => new Rectangle(bounds.Center.X - 390 + index * 410, bounds.Y + 418, 370, 84);
        /// <summary>Width of the clickable arrow zone at each end of a stepper.</summary>
        public const int StepperArrowWidth = 44;
        /// <summary>BEGIN ENDLESS RUN / LAUNCH MISSION.</summary>
        public static Rectangle LoadoutLaunch(Rectangle bounds) => new Rectangle(bounds.Center.X - 210, bounds.Bottom - 102, 420, 50);

        /// <summary>Briefing / story card panel and its buttons (one wide button, or two route buttons).</summary>
        public static readonly Rectangle StoryPanel = new Rectangle(180, 174, 920, 330);
        public static Rectangle StoryButton(int count, int index) => count > 1 ? new Rectangle(264 + index * 388, 545, 364, 58) : new Rectangle(342, 545, 596, 58);

        /// <summary>Mission select: rows on the left, the selected mission's preview on the right, act page arrows by the header.</summary>
        public static Rectangle MissionRow(Rectangle bounds, int index) => new Rectangle(bounds.X + 80, bounds.Y + 128 + index * 62, 540, 54);
        public static Rectangle MissionPreview(Rectangle bounds) => new Rectangle(bounds.X + 650, bounds.Y + 128, 550, 400);
        public static Rectangle MissionPageArrow(Rectangle bounds, int direction) => new Rectangle(bounds.Center.X + direction * 300 - 22, bounds.Y + 58, 44, 40);

        public static int FindMissionRow(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (MissionRow(bounds, i).Contains(point)) return i;
            return -1;
        }

        // Upgrade table (sandbox RUN UPGRADES): rows of 62 px that scroll to keep the selection centred.
        public const int UpgradeTableRowHeight = 62, UpgradeTableHeader = 42, UpgradeTableFooter = 24;

        public static int UpgradeTableVisibleRows(Rectangle bounds) =>
            System.Math.Max(1, (bounds.Height - UpgradeTableHeader - UpgradeTableFooter - 12) / UpgradeTableRowHeight);

        public static int UpgradeTableFirst(Rectangle bounds, int selected, int count)
        {
            int visible = UpgradeTableVisibleRows(bounds);
            return System.Math.Clamp(selected - visible / 2, 0, System.Math.Max(0, count - visible));
        }

        public static Rectangle UpgradeTableRow(Rectangle bounds, int local) =>
            new Rectangle(bounds.X + 12, bounds.Y + UpgradeTableHeader + local * UpgradeTableRowHeight, bounds.Width - 24, UpgradeTableRowHeight - 5);

        /// <summary>Entry index under <paramref name="point"/> with the table scrolled for <paramref name="selected"/>, or -1.</summary>
        public static int FindUpgradeTableRow(Rectangle bounds, int selected, int count, Point point)
        {
            int first = UpgradeTableFirst(bounds, selected, count);
            for (int local = 0; local < UpgradeTableVisibleRows(bounds) && first + local < count; local++)
                if (UpgradeTableRow(bounds, local).Contains(point)) return first + local;
            return -1;
        }

        /// <summary>Level-up: <paramref name="count"/> large cards side by side (drawn by the large card layout, hit-tested by the game).</summary>
        public static Rectangle LevelUpCard(Rectangle bounds, int index, int count)
        {
            count = System.Math.Max(1, count);
            const int gap = 24;
            int width = (bounds.Width - 140 - gap * (count - 1)) / count;
            return new Rectangle(bounds.X + 70 + index * (width + gap), bounds.Y + 145, width, 420);
        }

        /// <summary>Level-up: action button <paramref name="index"/> of <paramref name="count"/> (REROLL, BANISH), centred under the cards.</summary>
        public static Rectangle CardAction(Rectangle bounds, int index, int count)
        {
            const int width = 300, height = 48, gap = 24;
            count = System.Math.Max(1, count);
            int row = count * width + (count - 1) * gap;
            return new Rectangle(bounds.Center.X - row / 2 + index * (width + gap), bounds.Y + 584, width, height);
        }

        public static int FindCardAction(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (CardAction(bounds, i, count).Contains(point)) return i;
            return -1;
        }

        public static int FindLevelUpCard(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (LevelUpCard(bounds, i, count).Contains(point)) return i;
            return -1;
        }

        /// <summary>Rank pip <paramref name="pip"/> of <paramref name="maxRank"/>, centred on <paramref name="center"/>.</summary>
        public static Rectangle RankPip(Point center, int pip, int maxRank, int width, int height, int gap)
        {
            maxRank = System.Math.Max(1, maxRank);
            int total = maxRank * width + (maxRank - 1) * gap;
            return new Rectangle(center.X - total / 2 + pip * (width + gap), center.Y - height / 2, width, height);
        }

        /// <summary>Ladder list rows (UseLadderLayout), top to bottom.</summary>
        public static Rectangle LadderRow(Rectangle bounds, int index) => new Rectangle(bounds.X + 70, bounds.Y + 140 + index * 44, 780, 38);
        public static Rectangle LadderSide(Rectangle bounds) => new Rectangle(bounds.Right - 390, bounds.Y + 140, 320, 300);

        public static int FindLadderRow(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (LadderRow(bounds, i).Contains(point)) return i;
            return -1;
        }

        public static Rectangle BackButton(Rectangle bounds) => new Rectangle(bounds.Right - 220, bounds.Bottom - 65, 170, 38);
        /// <summary>Firmware / printer BACK.</summary>
        public static Rectangle StoryBackButton(Rectangle bounds) => new Rectangle(bounds.Right - 200, bounds.Bottom - 60, 140, 36);

        public static Rectangle PauseButton(Rectangle bounds, int index) => new Rectangle(bounds.Center.X - 154, bounds.Center.Y - 60 + index * 64, 308, 48);
        public static Rectangle ResultsContinue(Rectangle bounds) => new Rectangle(bounds.Center.X - 170, bounds.Center.Y + 185, 340, 42);
        public static Rectangle FirmwareCard(Rectangle bounds, int index) => new Rectangle(bounds.X + 80, bounds.Y + 130 + index * 140, bounds.Width - 160, 120);
        public static Rectangle PrinterTab(Rectangle bounds, int tab) => new Rectangle(bounds.X + 70 + tab * 202, bounds.Y + 84, 190, 34);
        public static Rectangle PrinterInspector(Rectangle bounds) => new Rectangle(bounds.Right - 540, bounds.Y + 132, 460, 420);
        public static Rectangle PrinterAction(Rectangle bounds)
        {
            var inspector = PrinterInspector(bounds);
            return new Rectangle(inspector.X + 24, inspector.Bottom - 65, inspector.Width - 48, 44);
        }
    }
}
