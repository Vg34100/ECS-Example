using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigLiftChoice { GoDeeper, ClockOut, RefillFuel, Heal, Back }

    /// <summary>
    /// The lift panel's rows and rectangles (1280x720 frame), shared by <c>DigShiftSystem</c> (input, hit tests) and
    /// <c>DigShiftRenderSystem</c> (drawing), so what is drawn is what is clicked.
    /// </summary>
    public static class DigLiftPanel
    {
        public const int InfoTop = 100, InfoLine = 28, RowHeight = 48;

        /// <summary>Info lines above the rows: carrying, depth bonus, clock-out total, next (+ fuel / health at a station).</summary>
        public static int InfoLines(DigLevelComponent level) => level.Station ? 5 : 4;

        /// <summary>The panel, sized to its content and centred on the 1280x720 frame.</summary>
        public static Rectangle Frame(DigLevelComponent level)
        {
            int height = InfoTop + InfoLines(level) * InfoLine + 24 + Choices(level).Count * RowHeight + 34;
            return new Rectangle(380, 360 - height / 2, 520, height);
        }

        public static List<DigLiftChoice> Choices(DigLevelComponent level)
        {
            var rows = new List<DigLiftChoice>();
            if (!level.Last) rows.Add(DigLiftChoice.GoDeeper);
            rows.Add(DigLiftChoice.ClockOut);
            if (level.Station)
            {
                rows.Add(DigLiftChoice.RefillFuel);
                rows.Add(DigLiftChoice.Heal);
            }
            rows.Add(DigLiftChoice.Back);
            return rows;
        }

        public static Rectangle Row(DigLevelComponent level, int index)
        {
            var frame = Frame(level);
            return new Rectangle(frame.X + 40, frame.Y + InfoTop + InfoLines(level) * InfoLine + 24 + index * RowHeight, frame.Width - 80, 42);
        }

        public static string Label(DigLiftChoice choice, DigLevelComponent level) => choice switch
        {
            DigLiftChoice.GoDeeper => $"GO DEEPER  -  LEVEL {level.Level + 2}",
            DigLiftChoice.ClockOut => level.Last ? "CLOCK OUT  -  SHIFT COMPLETE" : "CLOCK OUT  -  BANK AND END SHIFT",
            DigLiftChoice.RefillFuel => "REFILL DRILL FUEL  (FREE)",
            DigLiftChoice.Heal => $"PATCH UP  +1 HP  ({DigShiftRules.HealCost} GOLD)",
            _ => "KEEP DIGGING",
        };
    }
}
