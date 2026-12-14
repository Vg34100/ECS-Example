using System;
using System.Globalization;

namespace ECS_Base.Mechanics.RunModes.Data
{
    /// <summary>
    /// Seeds from the calendar for daily runs: a day is the integer yyyymmdd of the local date, and its seed is a stable
    /// hash of that number (and an optional salt), the same on every machine and every launch (never
    /// <see cref="string.GetHashCode"/>, which changes per process).
    /// </summary>
    public static class DateSeed
    {
        /// <summary>The local date as yyyymmdd (20261213).</summary>
        public static int Today() => DayOf(DateTime.Now);

        public static int DayOf(DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;

        public static DateTime DateOf(int day)
        {
            int year = Math.Clamp(day / 10000, 1, 9999), month = Math.Clamp(day / 100 % 100, 1, 12);
            return new DateTime(year, month, Math.Clamp(day % 100, 1, DateTime.DaysInMonth(year, month)));
        }

        /// <summary>The calendar day after <paramref name="day"/> (month and year roll over).</summary>
        public static int Next(int day) => DayOf(DateOf(day).AddDays(1));

        /// <summary>"13 DEC 2026".</summary>
        public static string Label(int day) => DateOf(day).ToString("d MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

        /// <summary>Save key for a day ("20261213").</summary>
        public static string Key(int day) => day.ToString(CultureInfo.InvariantCulture);

        /// <summary>A stable seed for <paramref name="day"/>; different salts give independent seeds for the same day.</summary>
        public static int Seed(int day, int salt = 0)
        {
            unchecked
            {
                ulong z = (ulong)(uint)day * 0x9E3779B97F4A7C15UL + (ulong)(uint)salt * 0xBF58476D1CE4E5B9UL + 0x94D049BB133111EBUL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (int)(z & 0x7FFFFFFF);
            }
        }

        /// <summary>A seed per named stream ("waves", "upgrades") of one day.</summary>
        public static int Seed(int day, string stream) => Seed(day, StableHash(stream));

        /// <summary>FNV-1a over the characters: stable across processes.</summary>
        public static int StableHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text ?? "") { hash ^= c; hash *= 16777619; }
                return (int)(hash & 0x7FFFFFFF);
            }
        }
    }
}
