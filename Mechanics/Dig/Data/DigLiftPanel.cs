using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    public enum DigLiftChoice { GoDeeper, ClockOut, RefillFuel, Heal, Back }

    /// <summary>
    /// The lift panel's rows and rectangles (1280x720 frame), shared by <c>DigShiftSystem</c> (input, hit tests) and
    /// <c>DigHudRenderer.LiftPanel</c> (drawing), so what is drawn is what is clicked.
    /// </summary>
    public static class DigLiftPanel
    {
        /// <summary>Header plate (title at scale 3), level band, work-order paper, rows, footer hint.</summary>
        public const int Width = 580, Header = 37, BandTop = 46, BandHeight = 28, InfoTop = 92, InfoLine = 26, PaperPad = 8, RowGap = 16, RowHeight = 48, RowInner = 42, Footer = 34;

        /// <summary>Info lines on the work order: carrying, depth bonus, clock-out total, what going deeper risks (not on the
        /// last level), next (+ fuel / suit at a station).</summary>
        public static int InfoLines(DigLevelComponent level) => (level.Station ? 5 : 4) + (level.Last ? 0 : 1);

        private static int RowsTop(DigLevelComponent level) => InfoTop + InfoLines(level) * InfoLine + PaperPad + RowGap;

        /// <summary>The panel, sized to its content and centred on the 1280x720 frame.</summary>
        public static Rectangle Frame(DigLevelComponent level)
        {
            int height = RowsTop(level) + Choices(level).Count * RowHeight + Footer;
            return new Rectangle(640 - Width / 2, 360 - height / 2, Width, height);
        }

        /// <summary>The level band under the header (LEVEL n/9, biome and its level).</summary>
        public static Rectangle Band(DigLevelComponent level)
        {
            var frame = Frame(level);
            return new Rectangle(frame.X + 24, frame.Y + BandTop, frame.Width - 48, BandHeight);
        }

        /// <summary>The work-order paper holding the info lines.</summary>
        public static Rectangle Paper(DigLevelComponent level)
        {
            var frame = Frame(level);
            return new Rectangle(frame.X + 24, frame.Y + InfoTop - PaperPad, frame.Width - 48, InfoLines(level) * InfoLine + PaperPad * 2);
        }

        /// <summary>The station's status line: fuel and suit, or just the suit before the drill license.</summary>
        public static (string Label, string Value) StationLine(DigLevelComponent level, DigPlayerComponent dig, float health, float maxHealth) =>
            level.FuelLocked || dig.FuelMax <= 0f
                ? ("SUIT", $"{health:0}/{maxHealth:0} HP")
                : ("FUEL / SUIT", $"{(int)dig.Fuel}/{(int)dig.FuelMax}  {health:0}/{maxHealth:0} HP");

        public static List<DigLiftChoice> Choices(DigLevelComponent level)
        {
            var rows = new List<DigLiftChoice>();
            if (!level.Last) rows.Add(DigLiftChoice.GoDeeper);
            rows.Add(DigLiftChoice.ClockOut);
            if (level.Station)
            {
                if (!level.FuelLocked) rows.Add(DigLiftChoice.RefillFuel); // needs the drill license
                rows.Add(DigLiftChoice.Heal);
            }
            rows.Add(DigLiftChoice.Back);
            return rows;
        }

        public static Rectangle Row(DigLevelComponent level, int index)
        {
            var frame = Frame(level);
            return new Rectangle(frame.X + 40, frame.Y + RowsTop(level) + index * RowHeight, frame.Width - 80, RowInner);
        }

        /// <summary>The row label with the stakes on it: CLOCK OUT shows what it banks, GO DEEPER what it carries down.</summary>
        public static string Label(DigLiftChoice choice, DigLevelComponent level, int bank, int risk) => choice switch
        {
            DigLiftChoice.GoDeeper => $"GO DEEPER: RISK {risk} GOLD",
            DigLiftChoice.ClockOut => $"CLOCK OUT: BANK {bank} GOLD",
            _ => Label(choice, level),
        };

        public static string Label(DigLiftChoice choice, DigLevelComponent level) => choice switch
        {
            DigLiftChoice.GoDeeper => $"GO DEEPER: LEVEL {level.Level + 2}",
            DigLiftChoice.ClockOut => level.Last ? "CLOCK OUT: SHIFT COMPLETE" : "CLOCK OUT: BANK AND END SHIFT",
            DigLiftChoice.RefillFuel => "REFILL DRILL FUEL (FREE)",
            DigLiftChoice.Heal => $"PATCH UP +1 HP ({DigShiftRules.HealCost} GOLD)",
            _ => "KEEP DIGGING",
        };
    }
}
