using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// A track's harmony as data the mixer can read without parsing: a scale (root + intervals) and one chord per bar.
    /// One-shot musical events (<see cref="MusicOneShot"/>) ask it for "chord tone n" or "scale degree n" so a game
    /// event always lands in key, on whatever chord is playing at that moment.
    /// </summary>
    public sealed class MusicHarmony
    {
        public static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        public static readonly int[] NaturalMinor = { 0, 2, 3, 5, 7, 8, 10 };
        public static readonly int[] HarmonicMinor = { 0, 2, 3, 5, 7, 8, 11 };
        public static readonly int[] Phrygian = { 0, 1, 3, 5, 7, 8, 10 };
        public static readonly int[] MinorPentatonic = { 0, 3, 5, 7, 10 };

        /// <summary>Pitch class of the scale root (0 = C).</summary>
        public int ScaleRoot { get; }
        /// <summary>Ascending semitone offsets from the root, starting with 0.</summary>
        public int[] Scale { get; }
        public int Bars => _chordRoots.Length;

        private readonly int[] _chordRoots;
        private readonly int[][] _chordIntervals;

        /// <param name="scaleRoot">Root note name without octave ("A", "F#", "Bb").</param>
        /// <param name="chordPerBar">Chord symbols as understood by <see cref="MusicPattern.Chord"/>, one per bar.</param>
        public MusicHarmony(string scaleRoot, int[] scale, IReadOnlyList<string> chordPerBar)
        {
            ScaleRoot = ((MusicPattern.Note(scaleRoot + "4") % 12) + 12) % 12;
            Scale = scale ?? NaturalMinor;
            int bars = Math.Max(1, chordPerBar?.Count ?? 0);
            _chordRoots = new int[bars];
            _chordIntervals = new int[bars][];
            for (int bar = 0; bar < bars; bar++)
            {
                if (chordPerBar == null || chordPerBar.Count == 0)
                {
                    _chordRoots[bar] = ScaleRoot;
                    _chordIntervals[bar] = new[] { Scale[0], Scale[Math.Min(2, Scale.Length - 1)], Scale[Math.Min(4, Scale.Length - 1)] };
                    continue;
                }
                int[] pitches = MusicPattern.Chord(chordPerBar[bar], 4);
                _chordRoots[bar] = pitches[0] % 12;
                var intervals = new int[pitches.Length];
                for (int i = 0; i < pitches.Length; i++) intervals[i] = pitches[i] - pitches[0];
                _chordIntervals[bar] = intervals;
            }
        }

        /// <summary>Number of tones in the chord of <paramref name="bar"/> (wraps around the loop).</summary>
        public int ChordSize(int bar) => _chordIntervals[Mod(bar, Bars)].Length;

        /// <summary>
        /// MIDI pitch of chord tone <paramref name="index"/> of the chord in <paramref name="bar"/>, root in
        /// <paramref name="octave"/>. Indexes past the chord size climb an octave each time round (an arpeggio).
        /// </summary>
        public int ChordTone(int bar, int index, int octave)
        {
            bar = Mod(bar, Bars);
            var intervals = _chordIntervals[bar];
            int n = intervals.Length;
            int octaves = index >= 0 ? index / n : -((-index + n - 1) / n);
            int i = Mod(index, n);
            return 12 * (octave + 1) + _chordRoots[bar] + intervals[i] + 12 * octaves;
        }

        /// <summary>MIDI pitch of scale degree <paramref name="degree"/> (0 = root) with the root in <paramref name="octave"/>.</summary>
        public int ScaleDegree(int degree, int octave)
        {
            int n = Scale.Length;
            int octaves = degree >= 0 ? degree / n : -((-degree + n - 1) / n);
            return 12 * (octave + 1) + ScaleRoot + Scale[Mod(degree, n)] + 12 * octaves;
        }

        /// <summary>Nearest pitch of this harmony's scale (ties resolve downward).</summary>
        public int Snap(int pitch) => SnapToScale(pitch, ScaleRoot, Scale);

        /// <summary>Nearest pitch whose pitch class is in <paramref name="scale"/> rooted at <paramref name="root"/>; ties resolve downward.</summary>
        public static int SnapToScale(int pitch, int root, int[] scale)
        {
            for (int distance = 0; distance < 12; distance++)
            {
                if (InScale(pitch - distance, root, scale)) return pitch - distance;
                if (InScale(pitch + distance, root, scale)) return pitch + distance;
            }
            return pitch;
        }

        public static bool InScale(int pitch, int root, int[] scale)
        {
            int pc = Mod(pitch - root, 12);
            foreach (int s in scale) if (Mod(s, 12) == pc) return true;
            return false;
        }

        /// <summary>Moves <paramref name="pitch"/> by whole octaves until it fits in [low, high] (clamped if the range is under an octave).</summary>
        public static int FoldIntoRange(int pitch, int low, int high)
        {
            if (high < low) return pitch;
            while (pitch > high && pitch - 12 >= low) pitch -= 12;
            while (pitch < low && pitch + 12 <= high) pitch += 12;
            return Math.Clamp(pitch, low, high);
        }

        private static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    }
}
