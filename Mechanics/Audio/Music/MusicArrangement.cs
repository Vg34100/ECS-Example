using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Builds a long track from named sections (intro, A, B, bridge, outro...) played in a given order, so a loop can run
    /// two or three minutes without repeating itself while the track file stays short. Each section is a small function
    /// that writes notes into the track's layers (by layer name) relative to the section start; it is called once per
    /// appearance and is told which appearance this is (<see cref="MusicSection.Pass"/>), so a repeat can vary.
    /// </summary>
    /// <example>
    /// <code>
    /// var song = new MusicArrangement(16)
    ///     .Section("A", 8, s => { s.Add("pad", Pad(chordsA, 16)); s.Add("lead", s.Pass == 0 ? tune : MusicPattern.Octave(tune, 1)); })
    ///     .Section("B", 8, s => s.Add("pad", Pad(chordsB, 16)));
    /// song.Apply(track, "A B A B");
    /// </code>
    /// </example>
    public sealed class MusicArrangement
    {
        private sealed class Definition { public string Name; public int Bars; public Action<MusicSection> Write; }

        private readonly Dictionary<string, Definition> _sections = new Dictionary<string, Definition>();
        public int StepsPerBar { get; }

        public MusicArrangement(int stepsPerBar = 16) { StepsPerBar = Math.Max(1, stepsPerBar); }

        public MusicArrangement Section(string name, int bars, Action<MusicSection> write)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsWhiteSpace)) throw new ArgumentException($"bad section name '{name}'");
            _sections[name] = new Definition { Name = name, Bars = Math.Max(1, bars), Write = write };
            return this;
        }

        public bool Has(string name) => _sections.ContainsKey(name);

        /// <summary>Bars of the given order ("intro A A B A outro") without building anything.</summary>
        public int BarsOf(string order) => Parse(order).Sum(n => Get(n).Bars);

        /// <summary>
        /// Writes the sections in <paramref name="order"/> (names separated by spaces or '|') into <paramref name="track"/>'s
        /// layers, appended after any notes already there at the arrangement start, and sets <see cref="MusicTrack.Bars"/>
        /// to the total. Returns the per-bar section names (for tests and for building a harmony map).
        /// </summary>
        public string[] Apply(MusicTrack track, string order)
        {
            if (track.StepsPerBar != StepsPerBar) throw new InvalidOperationException($"{track.Name}: arrangement has {StepsPerBar} steps per bar, track {track.StepsPerBar}");
            var names = Parse(order);
            var passes = new Dictionary<string, int>();
            var barMap = new List<string>();
            int bar = 0;
            for (int index = 0; index < names.Count; index++)
            {
                var def = Get(names[index]);
                passes.TryGetValue(def.Name, out int pass);
                passes[def.Name] = pass + 1;
                var section = new MusicSection(def.Name, def.Bars, StepsPerBar, pass, index, names.Count,
                    index + 1 < names.Count ? names[index + 1] : null);
                def.Write?.Invoke(section);
                int offset = bar * StepsPerBar;
                foreach (var pair in section.Written)
                {
                    var layer = track.Layers.Find(l => l.Name == pair.Key)
                        ?? throw new InvalidOperationException($"{track.Name}: section {def.Name} writes to unknown layer '{pair.Key}'");
                    foreach (var note in pair.Value) layer.Notes.Add(note.Shift(offset));
                }
                for (int b = 0; b < def.Bars; b++) barMap.Add(def.Name);
                bar += def.Bars;
            }
            track.Bars = bar;
            return barMap.ToArray();
        }

        private Definition Get(string name) =>
            _sections.TryGetValue(name, out var def) ? def : throw new InvalidOperationException($"unknown section '{name}'");

        private static List<string> Parse(string order) =>
            order.Split(new[] { ' ', '\t', '\n', '\r', '|', ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    /// <summary>What a section writer sees: its size, which appearance this is, what comes next, and where to put notes.</summary>
    public sealed class MusicSection
    {
        public string Name { get; }
        public int Bars { get; }
        public int StepsPerBar { get; }
        public int Steps => Bars * StepsPerBar;
        /// <summary>0 the first time this section plays, 1 the second time...</summary>
        public int Pass { get; }
        /// <summary>Position of this section in the whole order, and the order's length.</summary>
        public int Index { get; }
        public int Count { get; }
        /// <summary>Name of the following section (null for the last one: the loop goes back to the first).</summary>
        public string Next { get; }
        public bool IsLast => Index == Count - 1;
        /// <summary>First step of the last bar (where fills go).</summary>
        public int LastBar => (Bars - 1) * StepsPerBar;

        internal readonly Dictionary<string, List<MusicNote>> Written = new Dictionary<string, List<MusicNote>>();

        internal MusicSection(string name, int bars, int stepsPerBar, int pass, int index, int count, string next)
        {
            Name = name; Bars = bars; StepsPerBar = stepsPerBar; Pass = pass; Index = index; Count = count; Next = next;
        }

        /// <summary>Adds notes (steps relative to the section start) to the layer named <paramref name="layer"/>.</summary>
        public MusicSection Add(string layer, IEnumerable<MusicNote> notes)
        {
            if (!Written.TryGetValue(layer, out var list)) Written[layer] = list = new List<MusicNote>();
            list.AddRange(notes);
            return this;
        }

        /// <summary>Adds a one-bar step pattern (see <see cref="MusicPattern.Steps"/>) to every bar of the section, except bars listed in <paramref name="skipBars"/>.</summary>
        public MusicSection EveryBar(string layer, string pattern, int pitch = 60, params int[] skipBars)
        {
            var bar = MusicPattern.Steps(pattern, pitch);
            for (int b = 0; b < Bars; b++)
                if (Array.IndexOf(skipBars, b) < 0) Add(layer, bar.Select(n => n.Shift(b * StepsPerBar)));
            return this;
        }

        /// <summary>Like <see cref="EveryBar"/> but the last bar plays <paramref name="fill"/> instead (a section-end fill).</summary>
        public MusicSection EveryBarWithFill(string layer, string pattern, string fill, int pitch = 60)
        {
            EveryBar(layer, pattern, pitch, Bars - 1);
            Add(layer, MusicPattern.Steps(fill, pitch, LastBar));
            return this;
        }
    }
}
