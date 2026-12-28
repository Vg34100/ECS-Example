using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Dev/offline tool: remembers every sound a game ASKED for (before any throttling), with the game time, so a scene can
    /// be mixed to a WAV later under different rules (before/after comparisons without opening an audio device).
    /// Off unless <see cref="Active"/>; the game sets <see cref="Clock"/> to its own time while recording.
    /// </summary>
    public static class SoundEventRecorder
    {
        public readonly struct SoundEvent
        {
            public readonly double Time;
            public readonly string Sound;
            public SoundEvent(double time, string sound) { Time = time; Sound = sound; }
        }

        public static bool Active;
        public static System.Func<double> Clock;
        private static readonly List<SoundEvent> Events = new List<SoundEvent>();

        public static IReadOnlyList<SoundEvent> Recorded => Events;

        public static void Note(string sound)
        {
            if (!Active || Clock == null) return;
            lock (Events) Events.Add(new SoundEvent(Clock(), sound));
        }

        public static void Clear() { lock (Events) Events.Clear(); }

        /// <summary>One line per event: "seconds sound".</summary>
        public static void Save(string path)
        {
            var text = new StringBuilder();
            lock (Events) foreach (var e in Events) text.Append(e.Time.ToString("0.0000", CultureInfo.InvariantCulture)).Append(' ').Append(e.Sound).Append('\n');
            File.WriteAllText(path, text.ToString());
        }

        public static List<SoundEvent> Load(string path)
        {
            var list = new List<SoundEvent>();
            foreach (var line in File.ReadAllLines(path))
            {
                var parts = line.Split(' ');
                if (parts.Length == 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double t)) list.Add(new SoundEvent(t, parts[1]));
            }
            return list;
        }
    }
}
