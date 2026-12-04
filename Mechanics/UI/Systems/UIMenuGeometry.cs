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
    }
}
