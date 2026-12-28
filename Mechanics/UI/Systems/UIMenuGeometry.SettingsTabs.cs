using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Settings with categories (UISelectionMenuComponent.SettingCategories): a category column on the left, the focused
    /// category's rows on the right (sub-headings where a section starts inside a category), a description panel under
    /// them. Layout pixels in a 1280x720 frame; the menu scale only shrinks it about the centre.
    /// </summary>
    public static partial class UIMenuGeometry
    {
        public const int SettingsTabTop = 112, SettingsTabRowHeight = 46, SettingsTabRowPitch = 54, SettingsTabHeadingHeight = 34;
        public const int SettingsTabCategoryHeight = 62, SettingsTabCategoryPitch = 72;
        public const int SettingsTabListX = 360, SettingsTabListWidth = 840, SettingsTabColumnX = 80, SettingsTabColumnWidth = 250;
        public const int SettingsTabDescriptionTop = 516, SettingsTabDescriptionHeight = 110;

        /// <summary>Category button <paramref name="index"/> in the left column.</summary>
        public static Rectangle SettingsCategory(Rectangle bounds, int index) =>
            new Rectangle(bounds.X + SettingsTabColumnX, bounds.Y + SettingsTabTop + index * SettingsTabCategoryPitch, SettingsTabColumnWidth, SettingsTabCategoryHeight);

        private static int CategoryOf(int[] categoryOf, int row) => categoryOf != null && row >= 0 && row < categoryOf.Length ? categoryOf[row] : 0;

        private static bool StartsSection(string[] sections, int row) =>
            sections != null && row >= 0 && row < sections.Length && !string.IsNullOrEmpty(sections[row]);

        /// <summary>True when <paramref name="row"/> draws a sub-heading: it starts a section and is not its category's first row.</summary>
        public static bool SettingsTabHasHeading(int[] categoryOf, string[] sections, int row)
        {
            if (!StartsSection(sections, row)) return false;
            int category = CategoryOf(categoryOf, row);
            for (int i = 0; i < row; i++) if (CategoryOf(categoryOf, i) == category) return true;
            return false;
        }

        /// <summary>Row <paramref name="row"/> placed among the rows of its own category.</summary>
        public static Rectangle SettingsTabRow(Rectangle bounds, int[] categoryOf, string[] sections, int row)
        {
            int category = CategoryOf(categoryOf, row);
            int local = 0, headings = 0;
            for (int i = 0; i <= row; i++)
            {
                if (CategoryOf(categoryOf, i) != category) continue;
                if (SettingsTabHasHeading(categoryOf, sections, i)) headings++;
                if (i < row) local++;
            }
            return new Rectangle(bounds.X + SettingsTabListX, bounds.Y + SettingsTabTop + local * SettingsTabRowPitch + headings * SettingsTabHeadingHeight,
                SettingsTabListWidth, SettingsTabRowHeight);
        }

        /// <summary>The sub-heading strip above a row (meaningful only when <see cref="SettingsTabHasHeading"/>).</summary>
        public static Rectangle SettingsTabHeading(Rectangle row) => new Rectangle(row.X, row.Y - SettingsTabHeadingHeight, row.Width, SettingsTabHeadingHeight - 6);

        /// <summary>Right-hand value area of a row.</summary>
        public static Rectangle SettingsTabControl(Rectangle row) => new Rectangle(row.Right - 380, row.Y + 6, 360, row.Height - 12);

        /// <summary>The ten-segment bar of a slider row (value text to its right).</summary>
        public static Rectangle SettingsTabSliderTrack(Rectangle row)
        {
            var control = SettingsTabControl(row);
            return new Rectangle(control.X, control.Center.Y - 8, control.Width - 84, 16);
        }

        /// <summary>Arrow buttons at the ends of a choice row's value area.</summary>
        public static Rectangle SettingsTabArrow(Rectangle row, int direction)
        {
            var control = SettingsTabControl(row);
            return direction < 0 ? new Rectangle(control.X + 60, control.Y, 40, control.Height) : new Rectangle(control.Right - 40, control.Y, 40, control.Height);
        }

        /// <summary>A toggle's OFF (false) or ON (true) half of its two-part pill.</summary>
        public static Rectangle SettingsTabPill(Rectangle row, bool on)
        {
            var control = SettingsTabControl(row);
            var pill = new Rectangle(control.Right - 168, control.Center.Y - 14, 168, 28);
            return on ? new Rectangle(pill.X + pill.Width / 2, pill.Y, pill.Width / 2, pill.Height) : new Rectangle(pill.X, pill.Y, pill.Width / 2, pill.Height);
        }

        /// <summary>Pip <paramref name="index"/> of <paramref name="count"/> under a choice value (centred between the arrows).</summary>
        public static Rectangle SettingsTabChoicePip(Rectangle row, int index, int count)
        {
            var left = SettingsTabArrow(row, -1);
            var right = SettingsTabArrow(row, 1);
            int center = (left.Right + right.X) / 2;
            const int width = 16, gap = 5;
            count = Math.Max(1, count);
            int total = count * width + (count - 1) * gap;
            return new Rectangle(center - total / 2 + index * (width + gap), row.Bottom - 9, width, 3);
        }

        /// <summary>Description panel of the focused row.</summary>
        public static Rectangle SettingsTabDescription(Rectangle bounds) =>
            new Rectangle(bounds.X + SettingsTabListX, bounds.Y + SettingsTabDescriptionTop, SettingsTabListWidth, SettingsTabDescriptionHeight);

        /// <summary>Live preview box at the right of the description panel.</summary>
        public static Rectangle SettingsTabPreview(Rectangle bounds)
        {
            var box = SettingsTabDescription(bounds);
            return new Rectangle(box.Right - 176, box.Y + 12, 160, box.Height - 24);
        }

        /// <summary>Row under <paramref name="point"/> among the rows of <paramref name="category"/>, or -1.</summary>
        public static int FindSettingsTabRow(Rectangle bounds, int[] categoryOf, string[] sections, int count, int category, Point point)
        {
            for (int i = 0; i < count; i++)
                if (CategoryOf(categoryOf, i) == category && SettingsTabRow(bounds, categoryOf, sections, i).Contains(point)) return i;
            return -1;
        }

        /// <summary>Category button under <paramref name="point"/>, or -1.</summary>
        public static int FindSettingsCategory(Rectangle bounds, int categories, Point point)
        {
            for (int i = 0; i < categories; i++) if (SettingsCategory(bounds, i).Contains(point)) return i;
            return -1;
        }
    }

    /// <summary>
    /// Keyboard / pad movement over categorized settings rows: Up / Down walk every row in category order (the category
    /// follows, wrapping at the ends, so a plain d-pad reaches everything); a page key jumps to the next category's first row.
    /// </summary>
    public static class UISettingsNavigation
    {
        /// <summary>Rows in walking order: category by category, rows in index order inside each.</summary>
        public static int[] Order(int[] categoryOf, int rows, int categories)
        {
            var order = new System.Collections.Generic.List<int>(rows);
            for (int c = 0; c < Math.Max(1, categories); c++)
                for (int i = 0; i < rows; i++)
                    if ((categoryOf != null && i < categoryOf.Length ? categoryOf[i] : 0) == c) order.Add(i);
            return order.ToArray();
        }

        public static int CategoryOf(int[] categoryOf, int row) => categoryOf != null && row >= 0 && row < categoryOf.Length ? categoryOf[row] : 0;

        /// <summary>The next (<paramref name="step"/> +1) or previous (-1) row in walking order, wrapping.</summary>
        public static int Move(int selected, int step, int[] categoryOf, int rows, int categories)
        {
            var order = Order(categoryOf, rows, categories);
            if (order.Length == 0) return 0;
            int at = Array.IndexOf(order, selected);
            if (at < 0) return order[0];
            return order[((at + Math.Sign(step)) % order.Length + order.Length) % order.Length];
        }

        /// <summary>First row of <paramref name="category"/>, or -1 when it has none.</summary>
        public static int FirstRow(int[] categoryOf, int rows, int category)
        {
            for (int i = 0; i < rows; i++) if (CategoryOf(categoryOf, i) == category) return i;
            return -1;
        }

        /// <summary>First row of the next (+1) or previous (-1) category that has rows, wrapping.</summary>
        public static int JumpCategory(int selected, int direction, int[] categoryOf, int rows, int categories)
        {
            int current = CategoryOf(categoryOf, selected);
            for (int k = 1; k <= categories; k++)
            {
                int category = ((current + Math.Sign(direction) * k) % categories + categories) % categories;
                int first = FirstRow(categoryOf, rows, category);
                if (first >= 0) return first;
            }
            return selected;
        }
    }
}
