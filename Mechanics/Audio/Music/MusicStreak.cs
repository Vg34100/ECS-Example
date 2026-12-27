using System;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// A climbing streak note (2026-12-27): every chained event (a kill) climbs one scale degree, a gap longer than
    /// <see cref="ResetSeconds"/> starts again from the bottom. At the top it rocks between the two highest degrees
    /// instead of folding back down, and every <see cref="AccentEvery"/>th event is an accent (louder, an octave up).
    /// Pure state + rules; the game turns the result into a quantized <see cref="MusicOneShotRequest"/>.
    /// </summary>
    public struct MusicStreak
    {
        /// <summary>Events in the current streak (0 = none yet).</summary>
        public int Count;
        /// <summary>Time of the last event, seconds (the caller's clock).</summary>
        public double LastAt;

        public readonly struct Rules
        {
            public readonly float ResetSeconds;
            /// <summary>Highest scale degree reached (14 = two octaves over the start in a 7-note scale).</summary>
            public readonly int TopDegree;
            public readonly int AccentEvery;
            public Rules(float resetSeconds, int topDegree, int accentEvery) { ResetSeconds = resetSeconds; TopDegree = Math.Max(1, topDegree); AccentEvery = Math.Max(0, accentEvery); }
        }

        public readonly struct Note
        {
            /// <summary>Scale degree above the streak's start note.</summary>
            public readonly int Degree;
            public readonly bool Accent;
            public readonly int Count;
            public Note(int degree, bool accent, int count) { Degree = degree; Accent = accent; Count = count; }
        }

        /// <summary>Registers one event at <paramref name="now"/> and returns its note.</summary>
        public Note Register(double now, Rules rules)
        {
            if (Count > 0 && now - LastAt > rules.ResetSeconds) Count = 0;
            Count++;
            LastAt = now;
            return NoteFor(Count, rules);
        }

        /// <summary>Note of the <paramref name="count"/>th event of a streak (1-based).</summary>
        public static Note NoteFor(int count, Rules rules)
        {
            int step = Math.Max(0, count - 1);
            int degree = step <= rules.TopDegree ? step : rules.TopDegree - ((step - rules.TopDegree) % 2);
            bool accent = rules.AccentEvery > 0 && count % rules.AccentEvery == 0;
            return new Note(degree, accent, count);
        }

        /// <summary>True when the streak has timed out at <paramref name="now"/>.</summary>
        public bool IsOver(double now, Rules rules) => Count == 0 || now - LastAt > rules.ResetSeconds;
    }
}
