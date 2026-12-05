using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Codex layout rectangles (menu layout pixels, see <see cref="UIMenuGeometry"/>): drawn by UIOverlayPanelSystem and
    /// hit-tested by game code with the same numbers. Hub: page tiles. Page: tabs, a scrolling card grid, a detail panel.
    /// </summary>
    public static class UICodexGeometry
    {
        // ---- hub ----
        public const int HubTileWidth = 260, HubTileHeight = 196, HubGap = 20, HubTop = 156, HubColumns = 4;

        /// <summary>Tile <paramref name="index"/> of <paramref name="count"/>: rows of four, the last row centred.</summary>
        public static Rectangle HubTile(Rectangle bounds, int index, int count)
        {
            int row = index / HubColumns;
            int inRow = Math.Min(HubColumns, count - row * HubColumns);
            int rowWidth = inRow * HubTileWidth + (inRow - 1) * HubGap;
            int x = bounds.Center.X - rowWidth / 2 + (index % HubColumns) * (HubTileWidth + HubGap);
            return new Rectangle(x, bounds.Y + HubTop + row * (HubTileHeight + HubGap), HubTileWidth, HubTileHeight);
        }

        public static int FindHubTile(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (HubTile(bounds, i, count).Contains(point)) return i;
            return -1;
        }

        // ---- page ----
        public const int TabTop = 96, TabHeight = 34, TabGap = 6, Left = 70, Right = 70;

        public static Rectangle Tab(Rectangle bounds, int index, int count)
        {
            count = Math.Max(1, count);
            int width = (bounds.Width - Left - Right - TabGap * (count - 1)) / count;
            return new Rectangle(bounds.X + Left + index * (width + TabGap), bounds.Y + TabTop, width, TabHeight);
        }

        public static int FindTab(Rectangle bounds, int count, Point point)
        {
            for (int i = 0; i < count; i++) if (Tab(bounds, i, count).Contains(point)) return i;
            return -1;
        }

        public const int Columns = 4, VisibleRows = 4, CardWidth = 128, CardHeight = 104, CardGap = 10, GridTop = 148;

        /// <summary>Card <paramref name="index"/> with <paramref name="firstRow"/> scrolled to the top (may be off the visible rows).</summary>
        public static Rectangle Card(Rectangle bounds, int index, int firstRow) =>
            new Rectangle(bounds.X + Left + index % Columns * (CardWidth + CardGap),
                bounds.Y + GridTop + (index / Columns - firstRow) * (CardHeight + CardGap), CardWidth, CardHeight);

        public static bool CardVisible(int index, int firstRow)
        {
            int row = index / Columns - firstRow;
            return index >= 0 && row >= 0 && row < VisibleRows;
        }

        /// <summary>The whole grid area (for wheel scrolling and the MORE markers).</summary>
        public static Rectangle Grid(Rectangle bounds) =>
            new Rectangle(bounds.X + Left, bounds.Y + GridTop, Columns * CardWidth + (Columns - 1) * CardGap, VisibleRows * CardHeight + (VisibleRows - 1) * CardGap);

        public static int RowCount(int count) => (Math.Max(0, count) + Columns - 1) / Columns;

        public static int MaxFirstRow(int count) => Math.Max(0, RowCount(count) - VisibleRows);

        /// <summary>The top row so <paramref name="selected"/> stays visible, moving as little as possible from <paramref name="firstRow"/>.</summary>
        public static int FirstRowFor(int selected, int count, int firstRow)
        {
            firstRow = Math.Clamp(firstRow, 0, MaxFirstRow(count));
            if (selected < 0 || selected >= count) return firstRow;
            int row = selected / Columns;
            if (row < firstRow) firstRow = row;
            else if (row >= firstRow + VisibleRows) firstRow = row - VisibleRows + 1;
            return Math.Clamp(firstRow, 0, MaxFirstRow(count));
        }

        public static int FindCard(Rectangle bounds, int count, int firstRow, Point point)
        {
            for (int i = 0; i < count; i++)
                if (CardVisible(i, firstRow) && Card(bounds, i, firstRow).Contains(point)) return i;
            return -1;
        }

        public static Rectangle Detail(Rectangle bounds)
        {
            var grid = Grid(bounds);
            int x = grid.Right + 22;
            return new Rectangle(x, bounds.Y + GridTop, bounds.Right - Right - x, 490);
        }

        /// <summary>The animated preview box inside the detail panel.</summary>
        public static Rectangle DetailPreview(Rectangle detail) => new Rectangle(detail.X + 18, detail.Y + 18, 136, 136);

        public static Rectangle Back(Rectangle bounds) => new Rectangle(bounds.Right - Right - 140, bounds.Bottom - 74, 140, 36);
    }
}
