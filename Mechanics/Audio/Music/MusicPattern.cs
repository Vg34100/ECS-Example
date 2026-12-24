using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Small helpers to write tracks as text: note names, chord symbols, step strings, melodies,
    /// and the usual parts derived from a chord progression (pads, basslines, arpeggios).
    /// </summary>
    public static class MusicPattern
    {
        private static readonly Dictionary<char, int> NaturalSemitone = new Dictionary<char, int>
        { ['C'] = 0, ['D'] = 2, ['E'] = 4, ['F'] = 5, ['G'] = 7, ['A'] = 9, ['B'] = 11 };

        /// <summary>MIDI number of a note name like "A4" (69), "C#3", "Bb2". C4 = 60.</summary>
        public static int Note(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("empty note");
            int i = 0;
            int semitone = RootSemitone(name, ref i);
            if (i >= name.Length || !int.TryParse(name.Substring(i), out int octave)) throw new FormatException($"note needs an octave: {name}");
            return 12 * (octave + 1) + semitone;
        }

        private static int RootSemitone(string text, ref int i)
        {
            char letter = char.ToUpperInvariant(text[i]);
            if (!NaturalSemitone.TryGetValue(letter, out int semitone)) throw new FormatException($"bad note letter in {text}");
            i++;
            if (i < text.Length && text[i] == '#') { semitone++; i++; }
            else if (i < text.Length && text[i] == 'b') { semitone--; i++; }
            return semitone;
        }

        /// <summary>
        /// Pitches of a chord symbol with its root in <paramref name="octave"/>, ascending.
        /// Qualities: "" (major), m, 7, m7, maj7, m9, add9, madd9, sus2, sus4, dim, 5. A "/X" bass is ignored (use the bassline).
        /// </summary>
        public static int[] Chord(string symbol, int octave = 3)
        {
            int slash = symbol.IndexOf('/');
            if (slash > 0) symbol = symbol.Substring(0, slash);
            int i = 0;
            int root = 12 * (octave + 1) + RootSemitone(symbol, ref i);
            string quality = symbol.Substring(i);
            int[] intervals = quality switch
            {
                "" => new[] { 0, 4, 7 },
                "m" => new[] { 0, 3, 7 },
                "7" => new[] { 0, 4, 7, 10 },
                "m7" => new[] { 0, 3, 7, 10 },
                "maj7" => new[] { 0, 4, 7, 11 },
                "m9" => new[] { 0, 3, 7, 10, 14 },
                "add9" => new[] { 0, 4, 7, 14 },
                "madd9" => new[] { 0, 3, 7, 14 },
                "sus2" => new[] { 0, 2, 7 },
                "sus4" => new[] { 0, 5, 7 },
                "dim" => new[] { 0, 3, 6 },
                "5" => new[] { 0, 7, 12 },
                _ => throw new FormatException($"unknown chord quality '{quality}' in {symbol}")
            };
            return intervals.Select(n => root + n).ToArray();
        }

        /// <summary>Root pitch class of a chord symbol, or of its slash bass when present ("C/E" -> E).</summary>
        public static int BassSemitone(string symbol)
        {
            int slash = symbol.IndexOf('/');
            string bass = slash > 0 ? symbol.Substring(slash + 1) : symbol;
            int i = 0;
            return (RootSemitone(bass, ref i) + 12) % 12;
        }

        /// <summary>
        /// One note per character: 'X' accent (1.0), 'x' normal (0.8), 'o' ghost (0.45); '.' or '-' rest; spaces and '|' ignored.
        /// </summary>
        public static List<MusicNote> Steps(string pattern, int pitch = 60, int startStep = 0, int length = 1)
        {
            var notes = new List<MusicNote>();
            int step = startStep;
            foreach (char c in pattern)
            {
                if (c == ' ' || c == '|') continue;
                float velocity = c switch { 'X' => 1f, 'x' => .8f, 'o' => .45f, _ => 0f };
                if (velocity > 0f) notes.Add(new MusicNote(step, length, pitch, velocity));
                step++;
            }
            return notes;
        }

        /// <summary>
        /// Sequential notes: "E5:4 D5:2 -:2 C5" where ":n" is the length in steps (default <paramref name="defaultLength"/>),
        /// "-" is a rest, and a trailing "!" accents (velocity 1) while the rest play at <paramref name="velocity"/>. '|' is ignored.
        /// </summary>
        public static List<MusicNote> Melody(string text, int startStep = 0, int defaultLength = 2, float velocity = .82f)
        {
            var notes = new List<MusicNote>();
            int step = startStep;
            // '|' is a bar marker: a separator anywhere (joined strings like "G5:8 |" + "E5:4" used to crash).
            foreach (var raw in text.Split(new[] { ' ', '\t', '\n', '\r', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string token = raw;
                bool accent = token.EndsWith("!");
                if (accent) token = token.TrimEnd('!');
                int length = defaultLength;
                int colon = token.IndexOf(':');
                if (colon >= 0)
                {
                    length = int.Parse(token.Substring(colon + 1));
                    token = token.Substring(0, colon);
                }
                if (token != "-") notes.Add(new MusicNote(step, length, Note(token), accent ? 1f : velocity));
                step += length;
            }
            return notes;
        }

        /// <summary>Copies <paramref name="notes"/> <paramref name="times"/> times, each copy <paramref name="periodSteps"/> later.</summary>
        public static List<MusicNote> Repeat(IEnumerable<MusicNote> notes, int periodSteps, int times)
        {
            var source = notes.ToList();
            var result = new List<MusicNote>(source.Count * Math.Max(0, times));
            for (int t = 0; t < times; t++) result.AddRange(source.Select(n => n.Shift(t * periodSteps)));
            return result;
        }

        /// <summary>Held chords, one symbol per bar; repeated symbols are tied into one long chord.</summary>
        public static List<MusicNote> Pad(IReadOnlyList<string> chordPerBar, int stepsPerBar, int octave = 3, float velocity = .8f)
        {
            var notes = new List<MusicNote>();
            int bar = 0;
            while (bar < chordPerBar.Count)
            {
                int end = bar + 1;
                while (end < chordPerBar.Count && chordPerBar[end] == chordPerBar[bar]) end++;
                foreach (int pitch in Chord(chordPerBar[bar], octave))
                    notes.Add(new MusicNote(bar * stepsPerBar, (end - bar) * stepsPerBar, pitch, velocity));
                bar = end;
            }
            return notes;
        }

        /// <summary>
        /// A bassline following the progression. <paramref name="barPattern"/> has one char per step:
        /// 'R' root, 'O' octave up, '5' fifth, '3' the chord's third, '7' a minor seventh, '.' rest, '-' holds the previous note.
        /// Lowercase 'r' / 'o' play softer. Slash chords use their bass note as the root.
        /// </summary>
        public static List<MusicNote> Bass(IReadOnlyList<string> chordPerBar, int stepsPerBar, string barPattern, int octave = 2)
        {
            var pattern = barPattern.Where(c => c != ' ' && c != '|').ToArray();
            var notes = new List<MusicNote>();
            for (int bar = 0; bar < chordPerBar.Count; bar++)
            {
                string chord = chordPerBar[bar];
                int root = 12 * (octave + 1) + BassSemitone(chord);
                int[] tones = Chord(chord, octave);
                int third = tones.Length > 1 ? tones[1] - tones[0] : 4;
                int stepIndex = 0;
                for (int s = 0; s < stepsPerBar; s++, stepIndex++)
                {
                    char c = pattern[stepIndex % pattern.Length];
                    if (c == '-' && notes.Count > 0)
                    {
                        var last = notes[^1];
                        if (last.Step + last.Length == bar * stepsPerBar + s)
                            notes[^1] = new MusicNote(last.Step, last.Length + 1, last.Pitch, last.Velocity);
                        continue;
                    }
                    int? offset = char.ToUpperInvariant(c) switch { 'R' => 0, 'O' => 12, '5' => 7, '3' => third, '7' => 10, _ => null };
                    if (offset == null) continue;
                    float velocity = char.IsLower(c) ? .6f : .9f;
                    notes.Add(new MusicNote(bar * stepsPerBar + s, 1, root + offset.Value, velocity));
                }
            }
            return notes;
        }

        /// <summary>
        /// Arpeggio over the progression: every <paramref name="rate"/> steps plays the chord tone named by the next
        /// entry of <paramref name="order"/> (indexes past the chord size climb an octave). Beat downbeats are accented.
        /// </summary>
        public static List<MusicNote> Arp(IReadOnlyList<string> chordPerBar, int stepsPerBar, int rate, int[] order,
            int octave = 4, int noteLength = 1, float velocity = .75f, int stepsPerBeat = 4)
        {
            var notes = new List<MusicNote>();
            int k = 0;
            for (int bar = 0; bar < chordPerBar.Count; bar++)
            {
                int[] tones = Chord(chordPerBar[bar], octave);
                for (int s = 0; s < stepsPerBar; s += rate, k++)
                {
                    int index = order[k % order.Length];
                    int pitch = tones[index % tones.Length] + 12 * (index / tones.Length);
                    int step = bar * stepsPerBar + s;
                    float v = step % stepsPerBeat == 0 ? Math.Min(1f, velocity + .2f) : velocity;
                    notes.Add(new MusicNote(step, noteLength, pitch, v));
                }
            }
            return notes;
        }

        /// <summary>Repeats a per-bar chord list until it covers <paramref name="bars"/> bars.</summary>
        public static string[] ChordLoop(int bars, params string[] chordPerBar)
        {
            var result = new string[bars];
            for (int i = 0; i < bars; i++) result[i] = chordPerBar[i % chordPerBar.Length];
            return result;
        }

        public static string[] Concat(params string[][] parts) => parts.SelectMany(p => p).ToArray();

        // ------------------------------------------------------------------ phrase helpers (2026-12-24)

        /// <summary>Every note moved by <paramref name="semitones"/>.</summary>
        public static List<MusicNote> Transpose(IEnumerable<MusicNote> notes, int semitones) =>
            notes.Select(n => new MusicNote(n.Step, n.Length, n.Pitch + semitones, n.Velocity)).ToList();

        /// <summary>Every note moved by whole octaves.</summary>
        public static List<MusicNote> Octave(IEnumerable<MusicNote> notes, int octaves) => Transpose(notes, 12 * octaves);

        /// <summary>Every note moved later by <paramref name="steps"/> (earlier when negative).</summary>
        public static List<MusicNote> Shift(IEnumerable<MusicNote> notes, int steps) => notes.Select(n => n.Shift(steps)).ToList();

        /// <summary>Time-stretches a phrase by a whole factor (2 = half speed: steps and lengths doubled).</summary>
        public static List<MusicNote> Stretch(IEnumerable<MusicNote> notes, int factor) =>
            notes.Select(n => new MusicNote(n.Step * factor, n.Length * factor, n.Pitch, n.Velocity)).ToList();

        /// <summary>Every velocity multiplied by <paramref name="scale"/> (clamped to 0..1).</summary>
        public static List<MusicNote> Velocity(IEnumerable<MusicNote> notes, float scale) =>
            notes.Select(n => new MusicNote(n.Step, n.Length, n.Pitch, Math.Clamp(n.Velocity * scale, 0f, 1f))).ToList();

        /// <summary>The notes starting in [<paramref name="fromStep"/>, <paramref name="toStep"/>), moved so the slice starts at step 0.</summary>
        public static List<MusicNote> Slice(IEnumerable<MusicNote> notes, int fromStep, int toStep) =>
            notes.Where(n => n.Step >= fromStep && n.Step < toStep).Select(n => n.Shift(-fromStep)).ToList();

        /// <summary>
        /// Moves each note by <paramref name="degrees"/> steps of a scale (a sequence that stays in key). Notes outside the
        /// scale snap down to the nearest scale tone first. <paramref name="scaleRoot"/> is a note name without octave.
        /// </summary>
        public static List<MusicNote> TransposeInScale(IEnumerable<MusicNote> notes, int degrees, string scaleRoot, int[] scale) =>
            notes.Select(n => new MusicNote(n.Step, n.Length, ScaleShift(n.Pitch, degrees, scaleRoot, scale), n.Velocity)).ToList();

        /// <summary>The pitch <paramref name="degrees"/> scale steps above (below when negative) <paramref name="pitch"/>.</summary>
        public static int ScaleShift(int pitch, int degrees, string scaleRoot, int[] scale)
        {
            int root = ((Note(scaleRoot + "4") % 12) + 12) % 12;
            int rel = pitch - root;
            int octave = (int)Math.Floor(rel / 12.0);
            int pc = rel - octave * 12;
            int degree = 0;
            for (int i = 0; i < scale.Length; i++) if (scale[i] <= pc) degree = i;
            int target = degree + degrees;
            int targetOctave = octave + (int)Math.Floor(target / (double)scale.Length);
            int targetDegree = ((target % scale.Length) + scale.Length) % scale.Length;
            return root + targetOctave * 12 + scale[targetDegree];
        }

        /// <summary>
        /// Small, deterministic life: velocities jitter by up to +-<paramref name="amount"/>, downbeats lean a little
        /// stronger, offbeats a little softer. Same seed = same result.
        /// </summary>
        public static List<MusicNote> Humanize(IEnumerable<MusicNote> notes, float amount = .08f, int seed = 1, int stepsPerBeat = 4)
        {
            var result = new List<MusicNote>();
            int i = 0;
            foreach (var n in notes)
            {
                float jitter = (Unit(seed, i++) * 2f - 1f) * amount;
                float lean = n.Step % (stepsPerBeat * 4) == 0 ? amount * .6f : n.Step % stepsPerBeat == 0 ? amount * .25f : -amount * .3f;
                result.Add(new MusicNote(n.Step, n.Length, n.Pitch, Math.Clamp(n.Velocity + jitter + lean, .05f, 1f)));
            }
            return result;
        }

        /// <summary>
        /// A variation of a phrase: with probability <paramref name="chance"/> per note, it moves to a neighboring scale
        /// tone (up or down one degree). The first and last note stay put so the phrase still starts and lands the same.
        /// </summary>
        public static List<MusicNote> Vary(IEnumerable<MusicNote> notes, string scaleRoot, int[] scale, float chance = .25f, int seed = 7)
        {
            var list = notes.ToList();
            var result = new List<MusicNote>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var n = list[i];
                if (i == 0 || i == list.Count - 1 || Unit(seed, i * 3) >= chance) { result.Add(n); continue; }
                int dir = Unit(seed, i * 3 + 1) < .5f ? -1 : 1;
                result.Add(new MusicNote(n.Step, n.Length, ScaleShift(n.Pitch, dir, scaleRoot, scale), n.Velocity));
            }
            return result;
        }

        /// <summary>A copy of the phrase <paramref name="delaySteps"/> later, softer and optionally transposed (a canon / answer).</summary>
        public static List<MusicNote> Echo(IEnumerable<MusicNote> notes, int delaySteps, float velocityScale = .6f, int semitones = 0) =>
            notes.Select(n => new MusicNote(n.Step + delaySteps, n.Length, n.Pitch + semitones, Math.Clamp(n.Velocity * velocityScale, 0f, 1f))).ToList();

        /// <summary>
        /// A drum roll that swells: one hit every <paramref name="every"/> steps from <paramref name="startStep"/> for
        /// <paramref name="steps"/> steps, velocity ramping from <paramref name="from"/> to <paramref name="to"/>.
        /// </summary>
        public static List<MusicNote> Roll(int startStep, int steps, int every = 1, float from = .3f, float to = 1f, int pitch = 60)
        {
            var notes = new List<MusicNote>();
            int count = Math.Max(1, (steps + every - 1) / every);
            for (int k = 0; k < count; k++)
            {
                float t = count == 1 ? 1f : k / (float)(count - 1);
                notes.Add(new MusicNote(startStep + k * every, every, pitch, from + (to - from) * t));
            }
            return notes;
        }

        /// <summary>A tom (or any pitched drum) run: one hit per entry of <paramref name="pitches"/>, every <paramref name="every"/> steps, getting louder.</summary>
        public static List<MusicNote> Fill(int startStep, int every, params int[] pitches)
        {
            var notes = new List<MusicNote>();
            for (int k = 0; k < pitches.Length; k++)
                notes.Add(new MusicNote(startStep + k * every, every, pitches[k], .6f + .4f * (pitches.Length == 1 ? 1f : k / (float)(pitches.Length - 1))));
            return notes;
        }

        /// <summary>A chord as one note per tone, each tone starting <paramref name="spreadSteps"/> after the last (a strum or a rolled harp chord).</summary>
        public static List<MusicNote> Strum(string chord, int step, int length, int octave = 4, int spreadSteps = 1, float velocity = .7f, bool down = false)
        {
            var tones = Chord(chord, octave);
            if (down) Array.Reverse(tones);
            return tones.Select((p, k) => new MusicNote(step + k * spreadSteps, Math.Max(1, length - k * spreadSteps), p, velocity)).ToList();
        }

        /// <summary>
        /// Chord stabs following the progression: every 'x' / 'X' / 'o' of the one-bar <paramref name="barPattern"/> plays the
        /// whole chord of that bar for <paramref name="length"/> steps ('X' accent, 'o' soft).
        /// </summary>
        public static List<MusicNote> Comp(IReadOnlyList<string> chordPerBar, int stepsPerBar, string barPattern, int octave = 4, int length = 2, float velocity = .6f)
        {
            var hits = Steps(barPattern);
            var notes = new List<MusicNote>();
            for (int bar = 0; bar < chordPerBar.Count; bar++)
            {
                var tones = Chord(chordPerBar[bar], octave);
                foreach (var hit in hits)
                {
                    if (hit.Step >= stepsPerBar) continue;
                    float v = Math.Clamp(velocity * hit.Velocity / .8f, 0f, 1f);
                    foreach (int pitch in tones) notes.Add(new MusicNote(bar * stepsPerBar + hit.Step, length, pitch, v));
                }
            }
            return notes;
        }

        private static float Unit(int seed, int i)
        {
            uint h = (uint)seed * 0x9E3779B1u ^ ((uint)i + 0x7F4A7C15u);
            h ^= h >> 16; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
