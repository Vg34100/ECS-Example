using System;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>Shared bounded grid navigation for inventories, catalogs, and card selectors.</summary>
    public static class UIGridNavigation
    {
        public static int Move(int selected, int count, int columns, UISelectionCommandComponent command)
        {
            if (count <= 0) return 0;
            columns = Math.Max(1, columns);
            selected = Math.Clamp(selected, 0, count - 1);
            int row = selected / columns;
            int column = selected % columns;
            if (command.Left && column > 0) selected--;
            else if (command.Right && column < columns - 1 && selected + 1 < count) selected++;
            else if (command.Up && row > 0) selected = Math.Max(0, selected - columns);
            else if (command.Down && selected + columns < count) selected += columns;
            return selected;
        }
    }
}
