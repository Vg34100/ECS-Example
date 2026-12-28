using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Records layout (UISelectionMenuComponent.UseRecordsLayout) in 1280x720 layout pixels: a header with page tabs, then
    /// either a leaderboard (board tabs, step strip, podium for places 1-3, a list for 4-10, details panel) or a list with
    /// group bars on the left. Drawn by UIOverlayPanelSystem, hit-tested by game code (pointer through UIScaling.MenuPointer).
    /// Pointer ids from <see cref="FindBoard"/> / <see cref="FindList"/>: row index (0..), <see cref="BoardTabId"/> + tab,
    /// <see cref="StepId"/> + step, <see cref="PageTabId"/> + page tab, -1 for nothing.
    /// </summary>
    public static class UIRecordsGeometry
    {
        public const int BoardTabId = 100, StepId = 200, PageTabId = 300;
        public const int Left = 60, ContentTop = 82, ContentBottom = 618;

        /// <summary>Header page tab (ACHIEVEMENTS / LEADERBOARDS) right of the title.</summary>
        public static Rectangle PageTab(Rectangle bounds, int index) => new Rectangle(bounds.X + 330 + index * 214, bounds.Y + 24, 204, 38);

        // ---------------- board ----------------

        public static Rectangle BoardTab(Rectangle bounds, int index) => new Rectangle(bounds.X + Left + index * 176, bounds.Y + ContentTop, 168, 38);

        /// <summary>Step chip <paramref name="index"/> (e.g. a VOLTAGE tier), after the strip's label.</summary>
        public static Rectangle Step(Rectangle bounds, int index) => new Rectangle(bounds.X + Left + 116 + index * 42, bounds.Y + 130, 36, 28);

        /// <summary>Podium block of place 1, 2 or 3 (<paramref name="index"/> 0..2): 1st in the middle and tallest.</summary>
        public static Rectangle Podium(Rectangle bounds, int index)
        {
            const int baseY = 356;
            return index switch
            {
                0 => new Rectangle(bounds.X + 290, bounds.Y + baseY - 176, 230, 176),
                1 => new Rectangle(bounds.X + Left, bounds.Y + baseY - 152, 220, 152),
                _ => new Rectangle(bounds.X + 530, bounds.Y + baseY - 140, 220, 140),
            };
        }

        /// <summary>List row for board index 3..9 (places 4-10).</summary>
        public static Rectangle ListRow(Rectangle bounds, int index) => new Rectangle(bounds.X + Left, bounds.Y + 366 + (index - 3) * 36, 690, 32);

        /// <summary>Where row <paramref name="index"/> of a board is drawn: the podium for 0..2, the list after.</summary>
        public static Rectangle BoardRow(Rectangle bounds, int index) => index < 3 ? Podium(bounds, index) : ListRow(bounds, index);

        public static Rectangle Details(Rectangle bounds) => new Rectangle(bounds.X + 790, bounds.Y + ContentTop, 430, ContentBottom - ContentTop);

        /// <summary>Most rows a board shows (places 1-10).</summary>
        public const int BoardRows = 10;

        public static int FindBoard(Rectangle bounds, int rows, int tabs, int steps, int pageTabs, Point point)
        {
            for (int i = 0; i < Math.Min(rows, BoardRows); i++) if (BoardRow(bounds, i).Contains(point)) return i;
            for (int i = 0; i < tabs; i++) if (BoardTab(bounds, i).Contains(point)) return BoardTabId + i;
            for (int i = 0; i < steps; i++) if (Step(bounds, i).Contains(point)) return StepId + i;
            for (int i = 0; i < pageTabs; i++) if (PageTab(bounds, i).Contains(point)) return PageTabId + i;
            return -1;
        }

        // ---------------- list ----------------

        public const int GroupHeaderHeight = 64, GroupPitch = 46, ListPitch = 62;

        /// <summary>The total panel at the top of the group column.</summary>
        public static Rectangle GroupTotal(Rectangle bounds) => new Rectangle(bounds.X + Left, bounds.Y + ContentTop, 300, GroupHeaderHeight - 8);

        public static Rectangle Group(Rectangle bounds, int index) =>
            new Rectangle(bounds.X + Left, bounds.Y + ContentTop + GroupHeaderHeight + index * GroupPitch, 300, GroupPitch - 6);

        public static int ListVisibleRows => (ContentBottom - ContentTop + 6) / ListPitch;

        /// <summary>First list row shown so <paramref name="selected"/> stays near the middle.</summary>
        public static int ListFirst(int selected, int count)
        {
            int visible = ListVisibleRows;
            return Math.Clamp(selected - visible / 2, 0, Math.Max(0, count - visible));
        }

        /// <summary>List row at visible slot <paramref name="local"/>.</summary>
        public static Rectangle ListItem(Rectangle bounds, int local) => new Rectangle(bounds.X + 390, bounds.Y + ContentTop + local * ListPitch, 830, ListPitch - 6);

        public static int FindList(Rectangle bounds, int selected, int count, int pageTabs, Point point)
        {
            int first = ListFirst(selected, count);
            for (int local = 0; local < ListVisibleRows && first + local < count; local++)
                if (ListItem(bounds, local).Contains(point)) return first + local;
            for (int i = 0; i < pageTabs; i++) if (PageTab(bounds, i).Contains(point)) return PageTabId + i;
            return -1;
        }
    }
}
