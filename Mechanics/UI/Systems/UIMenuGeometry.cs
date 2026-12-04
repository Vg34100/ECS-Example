using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Layout rectangles shared by <see cref="UIOverlayPanelSystem"/> (drawing) and game code (pointer hit-tests),
    /// in menu layout pixels (map the pointer with <see cref="UIScaling.MenuPointer(Point)"/> first).
    /// </summary>
    public static class UIMenuGeometry
    {
        /// <summary>A row of the plain list layout (no layout flag, no grid).</summary>
        public static Rectangle ListRow(Rectangle bounds, int index) => new Rectangle(bounds.X + 12, bounds.Y + 38 + index * 26, bounds.Width - 24, 22);

        public static int FindListRow(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (ListRow(bounds, i).Contains(point)) return i;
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
        public const int SettingsTop = 92, SettingsRowHeight = 34, SettingsSectionHeight = 26, SettingsWidth = 760;

        private static bool HasSection(string[] sections, int index) =>
            sections != null && index < sections.Length && !string.IsNullOrEmpty(sections[index]);

        public static Rectangle SettingsRow(Rectangle bounds, string[] sections, int index)
        {
            int headings = 0;
            for (int i = 0; i <= index; i++) if (HasSection(sections, i)) headings++;
            return new Rectangle(bounds.Center.X - SettingsWidth / 2, bounds.Y + SettingsTop + index * SettingsRowHeight + headings * SettingsSectionHeight,
                SettingsWidth, SettingsRowHeight - 5);
        }

        /// <summary>The heading strip above a row (only meaningful when the row starts a section).</summary>
        public static Rectangle SettingsSection(Rectangle bounds, string[] sections, int index)
        {
            var row = SettingsRow(bounds, sections, index);
            return new Rectangle(row.X, row.Y - SettingsSectionHeight, row.Width, SettingsSectionHeight);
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
    }
}
