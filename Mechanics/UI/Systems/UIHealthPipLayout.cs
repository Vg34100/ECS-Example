using System;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>How a health readout is drawn once it has to fit a width (see <see cref="UIHealthPipLayout"/>).</summary>
    public enum UIHealthReadoutForm
    {
        /// <summary>One row of pips (full size, or shrunk to fit).</summary>
        Row,
        /// <summary>Two or more rows of smaller pips, top row first.</summary>
        Rows,
        /// <summary>Too many pips for the rows: one bar with ticks and the health as a number.</summary>
        Bar
    }

    /// <summary>
    /// Where a <see cref="UIHeartsComponent"/>'s pips go, for a given max health. With no
    /// <see cref="UIHeartsComponent.MaxRowWidth"/> it is the classic single row. Otherwise the readout never gets wider
    /// than that: full-size pips while they fit; then one row of pips shrunk down to <see cref="UIHeartsComponent.MinPipSize"/>;
    /// then up to <see cref="UIHeartsComponent.MaxRows"/> rows of compact pips; past that, a bar plus a number. Pips stay
    /// the language as long as they can, so half pips (fractional damage) keep reading. Pure: tests and the game's HUD
    /// layout use it to place what sits around the readout.
    /// </summary>
    public readonly struct UIHealthPipLayout
    {
        /// <summary>Pixels the pip outline draws outside each pip.</summary>
        public const int Outline = 2;
        /// <summary>Bar form: bar height, and the room on its right for the number.</summary>
        public const int BarHeight = 16, BarNumberWidth = 48;

        public UIHealthReadoutForm Form { get; }
        public Vector2 Origin { get; }
        public int Pips { get; }
        public int PerRow { get; }
        public int Rows { get; }
        public int PipSize { get; }
        public int Spacing { get; }
        /// <summary>Bar form: the bar width (the number sits after it).</summary>
        public int BarWidth { get; }

        private UIHealthPipLayout(UIHealthReadoutForm form, Vector2 origin, int pips, int perRow, int rows, int pipSize, int spacing, int barWidth)
        {
            Form = form; Origin = origin; Pips = pips; PerRow = perRow; Rows = rows; PipSize = pipSize; Spacing = spacing; BarWidth = barWidth;
        }

        public static int PipCount(float maxHealth, int unitsPerHeart) =>
            Math.Max(0, (int)Math.Ceiling(maxHealth / (unitsPerHeart <= 0 ? 2 : unitsPerHeart) - 1e-4f));

        public static UIHealthPipLayout Compute(UIHeartsComponent hearts, float maxHealth)
        {
            int pips = PipCount(maxHealth, hearts.UnitsPerHeart);
            int size = Math.Max(1, hearts.HeartSize), spacing = Math.Max(0, hearts.HeartSpacing);
            float width = hearts.MaxRowWidth;
            if (width <= 0f || RowWidth(pips, size, spacing) <= width)
                return new UIHealthPipLayout(UIHealthReadoutForm.Row, hearts.Position, pips, Math.Max(1, pips), 1, size, spacing, 0);

            int minSize = Math.Clamp(hearts.MinPipSize > 0 ? hearts.MinPipSize : size, 1, size);
            for (int s = size - 1; s >= minSize; s--)
            {
                int sp = SpacingFor(s, size, spacing);
                if (RowWidth(pips, s, sp) <= width)
                    return new UIHealthPipLayout(UIHealthReadoutForm.Row, hearts.Position, pips, pips, 1, s, sp, 0);
            }

            int compactMax = Math.Clamp(hearts.CompactPipSize > 0 ? hearts.CompactPipSize : minSize, 1, size);
            int compactMin = Math.Clamp(hearts.CompactMinPipSize > 0 ? hearts.CompactMinPipSize : compactMax, 1, compactMax);
            for (int rows = 2; rows <= hearts.MaxRows; rows++)
            {
                int perRow = (pips + rows - 1) / rows;
                for (int s = compactMax; s >= compactMin; s--)
                {
                    int sp = SpacingFor(s, size, spacing);
                    if (RowWidth(perRow, s, sp) <= width)
                        return new UIHealthPipLayout(UIHealthReadoutForm.Rows, hearts.Position, pips, perRow, rows, s, sp, 0);
                }
            }
            return new UIHealthPipLayout(UIHealthReadoutForm.Bar, hearts.Position, pips, 0, 1, BarHeight, 0, Math.Max(8, (int)width - BarNumberWidth));
        }

        /// <summary>Spacing scaled with the pip (8 px at 26 keeps ~8/26 of the size), at least 3.</summary>
        private static int SpacingFor(int pipSize, int fullSize, int fullSpacing) =>
            Math.Max(3, (int)MathF.Round(pipSize * fullSpacing / (float)fullSize));

        private static float RowWidth(int count, int size, int spacing) => count <= 0 ? 0f : count * size + (count - 1) * spacing;

        /// <summary>Pip <paramref name="index"/> (0 = the first to fill, top-left). Not used in the bar form.</summary>
        public Rectangle Pip(int index)
        {
            int perRow = Math.Max(1, PerRow);
            int row = index / perRow, column = index % perRow;
            return new Rectangle((int)Origin.X + column * (PipSize + Spacing), (int)Origin.Y + row * (PipSize + Spacing), PipSize, PipSize);
        }

        /// <summary>Bar form: the bar itself.</summary>
        public Rectangle Bar => new Rectangle((int)Origin.X, (int)Origin.Y, BarWidth, BarHeight);

        /// <summary>Everything the readout draws (pip outlines included; the bar's number room included).</summary>
        public Rectangle Bounds
        {
            get
            {
                if (Form == UIHealthReadoutForm.Bar)
                    return new Rectangle((int)Origin.X - Outline, (int)Origin.Y - Outline, BarWidth + BarNumberWidth + Outline, BarHeight + Outline * 2);
                int columns = Math.Min(Math.Max(1, PerRow), Math.Max(1, Pips));
                int width = columns * PipSize + (columns - 1) * Spacing;
                int height = Rows * PipSize + (Rows - 1) * Spacing;
                return new Rectangle((int)Origin.X - Outline, (int)Origin.Y - Outline, width + Outline * 2, height + Outline * 2);
            }
        }
    }
}
