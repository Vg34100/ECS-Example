using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.DayCycle.Components;

namespace ECS_Base.Mechanics.DayCycle.Data
{
    /// <summary>Pure helpers for <see cref="TimeOfDayComponent"/>: moving the clock, skipping ahead, and blending keyframes.</summary>
    public static class TimeOfDay
    {
        /// <summary>Moves the clock by a fraction of a day, counting the days it wraps past midnight.</summary>
        public static void Advance(ref TimeOfDayComponent clock, float days)
        {
            if (days <= 0f) return;
            float t = clock.Time01 + days;
            int wraps = (int)MathF.Floor(t);
            clock.Day += wraps;
            clock.Time01 = t - wraps;
        }

        /// <summary>Skips forward to the next time the clock reads <paramref name="target01"/> (e.g. resting till morning).</summary>
        public static void SkipTo(ref TimeOfDayComponent clock, float target01)
        {
            target01 = Wrap(target01);
            float ahead = target01 - clock.Time01;
            if (ahead <= 0f) ahead += 1f;
            Advance(ref clock, ahead);
        }

        public static float Wrap(float t) => t - MathF.Floor(t);

        /// <summary>
        /// Finds the two keyframes around <paramref name="time01"/> in a looping list of times (sorted, 0..1) and how far
        /// it is from the first to the second (smoothed). Works across midnight (the last key blends into the first).
        /// </summary>
        public static (int from, int to, float k) Keys(IReadOnlyList<float> times, float time01)
        {
            int n = times.Count;
            if (n == 0) return (-1, -1, 0f);
            if (n == 1) return (0, 0, 0f);
            time01 = Wrap(time01);
            int to = 0;
            while (to < n && times[to] <= time01) to++;
            int from = (to - 1 + n) % n;
            to %= n;
            float span = times[to] - times[from];
            if (span <= 0f) span += 1f;
            float into = time01 - times[from];
            if (into < 0f) into += 1f;
            float k = Math.Clamp(into / span, 0f, 1f);
            return (from, to, k * k * (3f - 2f * k));
        }

        /// <summary>A label for the hour (for HUD and logs): NIGHT, DAWN, MORNING, NOON, AFTERNOON, DUSK.</summary>
        public static string PartOfDay(float time01)
        {
            time01 = Wrap(time01);
            return time01 switch
            {
                < .2f => "NIGHT",
                < .3f => "DAWN",
                < .45f => "MORNING",
                < .55f => "NOON",
                < .7f => "AFTERNOON",
                < .8f => "DUSK",
                _ => "NIGHT",
            };
        }
    }
}
