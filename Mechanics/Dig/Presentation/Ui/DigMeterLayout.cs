using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    public enum DigMeterMode { Pips, Bar }

    /// <summary>How a count meter (suit HP) fits its slot: one pip per point while they stay readable, otherwise a
    /// segmented bar (a tick every <see cref="PerTick"/> points) with the number beside it.</summary>
    public readonly struct DigMeterFit
    {
        public readonly DigMeterMode Mode;
        public readonly int Cell, Gap, PerTick;

        public DigMeterFit(DigMeterMode mode, int cell, int gap, int perTick)
        {
            Mode = mode; Cell = cell; Gap = gap; PerTick = perTick;
        }
    }

    /// <summary>
    /// Layout for meters that must never overflow their slot whatever the maximum (the hp:N footage key gives the
    /// suit huge pools). Pure geometry: DigUiTests check every rectangle stays inside its area for 1..999.
    /// </summary>
    public static class DigMeterLayout
    {
        public const int MaxPips = 12, MinCell = 8, MaxCell = 18, Gap = 3, MinTickSpacing = 4;
        private static readonly int[] TickSteps = { 1, 2, 5, 10, 25, 50, 100, 250, 500, 1000 };

        public static DigMeterFit Fit(int max, int width, int maxPips = MaxPips, int minCell = MinCell, int maxCell = MaxCell, int gap = Gap)
        {
            max = Math.Max(1, max);
            if (max <= maxPips)
            {
                int cell = Math.Min(maxCell, (width - (max - 1) * gap) / max);
                if (cell >= minCell) return new DigMeterFit(DigMeterMode.Pips, cell, gap, 1);
            }
            int per = TickSteps[TickSteps.Length - 1];
            foreach (int step in TickSteps)
            {
                int ticks = (max + step - 1) / step;
                if (width / (float)ticks >= MinTickSpacing) { per = step; break; }
            }
            return new DigMeterFit(DigMeterMode.Bar, 0, 0, per);
        }

        /// <summary>Pip <paramref name="index"/> in pip mode (left to right, full height of the area).</summary>
        public static Rectangle Pip(Rectangle area, DigMeterFit fit, int index) =>
            new Rectangle(area.X + index * (fit.Cell + fit.Gap), area.Y, fit.Cell, area.Height);

        /// <summary>The bar in bar mode: the area minus room on the right for the number ("37/40") at <paramref name="numberWidth"/>.</summary>
        public static Rectangle Bar(Rectangle area, int numberWidth, int pad = 6) =>
            new Rectangle(area.X, area.Y, Math.Max(8, area.Width - numberWidth - pad), area.Height);

        /// <summary>The x of tick <paramref name="k"/> (k * PerTick points) inside <paramref name="inner"/>.</summary>
        public static int TickX(Rectangle inner, int max, int points) => inner.X + (int)((long)inner.Width * points / Math.Max(1, max));

        /// <summary>Largest font scale (<paramref name="preferred"/> down to 1) at which "max/max" takes at most half the
        /// area's width and fits its height.</summary>
        public static int NumberScale(Rectangle area, int max, int preferred = 2)
        {
            string widest = Number(max, max);
            for (int s = preferred; s > 1; s--)
            {
                var size = DigPixelFont.Measure(widest, s);
                if (size.X <= area.Width / 2 && size.Y <= area.Height) return s;
            }
            return 1;
        }

        /// <summary>Where the number goes in bar mode (right-aligned, vertically centred).</summary>
        public static Rectangle NumberRect(Rectangle area, int max, int preferred = 2)
        {
            int scale = NumberScale(area, max, preferred);
            var size = DigPixelFont.Measure(Number(max, max), scale);
            return new Rectangle(area.Right - (int)size.X, area.Center.Y - (int)size.Y / 2, (int)size.X, (int)size.Y);
        }

        /// <summary>The text "hp/max" for bar mode.</summary>
        public static string Number(int value, int max) => $"{Math.Max(0, value)}/{Math.Max(1, max)}";
    }
}
