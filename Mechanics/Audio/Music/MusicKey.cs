using System;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// A key as plain data: tonic pitch class (0 = C) and major/minor. Jingles are written relative to a tonic and rendered
    /// in the key of whatever track is playing (2026-12-27).
    /// </summary>
    public readonly struct MusicKey : IEquatable<MusicKey>
    {
        public readonly int Tonic;
        public readonly bool Minor;

        public MusicKey(int tonic, bool minor = true) { Tonic = ((tonic % 12) + 12) % 12; Minor = minor; }

        /// <summary>From a note name without octave ("A", "F#", "Bb").</summary>
        public static MusicKey Of(string tonic, bool minor = true) => new MusicKey(MusicPattern.Note(tonic + "4"), minor);

        /// <summary>The key's scale intervals (natural minor or major).</summary>
        public int[] Scale => Minor ? MusicHarmony.NaturalMinor : MusicHarmony.Major;

        /// <summary>MIDI pitch of the tonic in <paramref name="octave"/> (C4 = 60).</summary>
        public int TonicPitch(int octave) => 12 * (octave + 1) + Tonic;

        /// <summary>Semitones from <paramref name="other"/>'s tonic to this one, folded into -6..+5 (the shortest pitch shift).</summary>
        public int ShiftFrom(MusicKey other)
        {
            int d = ((Tonic - other.Tonic) % 12 + 12) % 12;
            return d > 5 ? d - 12 : d;
        }

        public bool Equals(MusicKey other) => Tonic == other.Tonic && Minor == other.Minor;
        public override bool Equals(object obj) => obj is MusicKey k && Equals(k);
        public override int GetHashCode() => Tonic * 2 + (Minor ? 1 : 0);
        public override string ToString() => $"{Names[Tonic]}{(Minor ? "m" : "")}";

        private static readonly string[] Names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    }
}
