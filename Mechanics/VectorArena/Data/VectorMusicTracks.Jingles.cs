using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Audio.UiSounds;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 (2026-12-27) jingles and UI sounds, written as data with the same synth as the music. Jingles are written in
    /// scale degrees of any key (<see cref="MusicKey"/>), so each one plays in the key of the track that is running.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        // ------------------------------------------------------------------ jingle helpers

        /// <summary>MIDI pitch of scale degree <paramref name="degree"/> of <paramref name="key"/> (0 = tonic in <paramref name="octave"/>).</summary>
        private static int Deg(MusicKey key, int degree, int octave)
        {
            var scale = key.Scale;
            int n = scale.Length;
            int octaves = degree >= 0 ? degree / n : -((-degree + n - 1) / n);
            int index = ((degree % n) + n) % n;
            return key.TonicPitch(octave) + scale[index] + 12 * octaves;
        }

        /// <summary>A melody in scale degrees: "0:2 2:2 4:4 -:2 7:8" (degree:length in steps, '-' rest, '^'/'v' after the degree = one semitone up/down).</summary>
        private static List<MusicNote> DegMelody(MusicKey key, string text, int octave, float velocity = .85f, int start = 0)
        {
            var notes = new List<MusicNote>();
            int step = start;
            foreach (var token in text.Split(new[] { ' ', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                int length = parts.Length > 1 ? int.Parse(parts[1]) : 2;
                string d = parts[0];
                if (d != "-")
                {
                    int chroma = d.EndsWith("^") ? 1 : d.EndsWith("v") ? -1 : 0;
                    int degree = int.Parse(d.TrimEnd('^', 'v'));
                    notes.Add(new MusicNote(step, length, Deg(key, degree, octave) + chroma, velocity));
                }
                step += length;
            }
            return notes;
        }

        /// <summary>A diatonic triad on scale degree <paramref name="root"/>.</summary>
        private static IEnumerable<MusicNote> Triad(MusicKey key, int step, int length, int root, int octave, float velocity = .7f) =>
            new[] { root, root + 2, root + 4 }.Select(d => new MusicNote(step, length, Deg(key, d, octave), velocity));

        /// <summary>A major triad <paramref name="semitones"/> above the tonic (a bright final chord in any key).</summary>
        private static IEnumerable<MusicNote> MajorChord(MusicKey key, int step, int length, int semitones, int octave, float velocity = .7f) =>
            new[] { 0, 4, 7 }.Select(i => new MusicNote(step, length, key.TonicPitch(octave) + semitones + i, velocity));

        private static MusicTrack JingleShell(string name, float bpm, int bars)
        {
            var track = new MusicTrack(name) { Bpm = bpm, Bars = bars, DelayBeats = .5f, DelayFeedback = .3f, DelayMix = .35f, DelayTone = 3200f, TargetPeak = .89f };
            track.AddLayer(MusicLayer.Instrument("lead", Lead(SynthWave.Saw, 3000f), .4f, delay: .25f));
            track.AddLayer(MusicLayer.Instrument("lead2", Lead(SynthWave.Square, 2400f), .25f, pan: .2f, delay: .25f));
            track.AddLayer(MusicLayer.Instrument("pad", WarmPad(2400f, .05f), .22f, delay: .1f));
            track.AddLayer(MusicLayer.Instrument("bass", PluckBass(400f, 1500f, .3f), .45f));
            track.AddLayer(MusicLayer.Instrument("pluck", ArpPluck(.3f, 2200f), .22f, pan: -.2f, delay: .35f));
            track.AddLayer(MusicLayer.Instrument("bell", new SynthPatch
            {
                Model = SynthModel.Fm, FmRatio = 3.5f, FmIndex = 2f, FmIndexDecay = .12f, FmIndexSustain = .15f, ExpDecay = true,
                Attack = .001f, Decay = .9f, Sustain = 0f, Release = .5f, Cutoff = 8000f,
            }, .2f, pan: .25f, delay: .4f));
            track.AddLayer(MusicLayer.Drums("kick", DrumSound.Kick, .45f));
            track.AddLayer(MusicLayer.Drums("snare", DrumSound.Snare, .8f));
            track.AddLayer(MusicLayer.Drums("tom", DrumSound.Tom, .45f));
            track.AddLayer(MusicLayer.Drums("crash", DrumSound.Crash, .13f));
            return track;
        }

        private static MusicTrack Put(MusicTrack track, string layer, IEnumerable<MusicNote> notes)
        {
            track.Layers.First(l => l.Name == layer).Notes.AddRange(notes);
            return track;
        }

        private static MusicJingle Jingle(JingleKind kind, int priority, float duck, float gain, Func<MusicKey, MusicTrack> build, float tail = 1.2f) =>
            new MusicJingle { Name = kind.ToString(), Priority = priority, Duck = duck, Gain = gain, Build = build, TailSeconds = tail };

        // ------------------------------------------------------------------ the jingles

        private static IReadOnlyList<MusicJingle> _jingles;

        /// <summary>
        /// VECTOR's jingles. Priority: wave clear 1 &lt; level up 2 &lt; boss intro / unlock 3 &lt; boss defeated / run over 4
        /// &lt; new best / mission complete / failed 5 &lt; act complete 6. Duck = music level while it plays.
        /// </summary>
        public static IReadOnlyList<MusicJingle> Jingles => _jingles ??= new[]
        {
            // WAVE CLEAR: a quick upward pluck flourish and a bell (~1 s). Light: the next wave is seconds away.
            Jingle(JingleKind.WaveClear, 1, .7f, .55f, k =>
            {
                var t = JingleShell("wave-clear", 150f, 1);
                Put(t, "pluck", DegMelody(k, "0:1 2:1 4:1 7:3", 5, .9f));
                Put(t, "bell", DegMelody(k, "-:3 9:6", 5, .8f));
                return t;
            }, .8f),
            // LEVEL UP: a bright two-octave run up the scale into a held chord tone (~1.4 s).
            Jingle(JingleKind.LevelUp, 2, .55f, .6f, k =>
            {
                var t = JingleShell("level-up", 160f, 1);
                Put(t, "pluck", DegMelody(k, "0:1 2:1 4:1 6:1 7:1 9:1 11:1 14:5", 4, .85f));
                Put(t, "bell", DegMelody(k, "-:7 14:6", 5, .9f));
                Put(t, "pad", Triad(k, 7, 6, 0, 4, .5f));
                return t;
            }, 1f),
            // BOSS INTRO: low tonic hits, a semitone menace above, a tom roll and a crash (~2.6 s).
            Jingle(JingleKind.BossIntro, 3, .2f, .75f, k =>
            {
                var t = JingleShell("boss-intro", 120f, 1);
                Put(t, "bass", DegMelody(k, "0:2 0:2 -:2 0^:2 0:8", 1, 1f));
                Put(t, "lead2", DegMelody(k, "-:8 4:2 5v:6", 4, .75f));
                Put(t, "kick", MusicPattern.Steps("X.X...X.X.......", 60));
                Put(t, "tom", MusicPattern.Fill(8, 1, 50, 48, 45, 43, 41, 40, 38, 36));
                Put(t, "crash", MusicPattern.Steps("X", 60));
                return t;
            }, 1.4f),
            // BOSS DEFEATED: chord stabs VI - VII - I (major, the light comes back), a fanfare on top, a crash (~3 s).
            Jingle(JingleKind.BossDefeated, 4, .15f, .8f, k =>
            {
                var t = JingleShell("boss-defeated", 140f, 2);
                int six = k.Minor ? 8 : 9, seven = k.Minor ? 10 : 11;
                Put(t, "pad", MajorChord(k, 0, 3, six - 12, 4).Concat(MajorChord(k, 3, 3, seven - 12, 4)).Concat(MajorChord(k, 6, 14, 0, 4)));
                Put(t, "lead", new[] { new MusicNote(0, 3, k.TonicPitch(5) + six - 12 + 7, .9f), new MusicNote(3, 3, k.TonicPitch(5) + seven - 12 + 7, .9f),
                    new MusicNote(6, 4, k.TonicPitch(5) + 7, 1f), new MusicNote(10, 10, k.TonicPitch(5) + 12, 1f) });
                Put(t, "bass", new[] { new MusicNote(0, 3, k.TonicPitch(2) + six, .9f), new MusicNote(3, 3, k.TonicPitch(2) + seven, .9f), new MusicNote(6, 10, k.TonicPitch(2) + 12, 1f) });
                Put(t, "kick", MusicPattern.Steps("X..X..X.........", 60));
                Put(t, "snare", MusicPattern.Steps("X..X..X.........", 60));
                Put(t, "crash", MusicPattern.Steps("......X", 60));
                return t;
            }, 1.6f),
            // RUN OVER: a slow fall down the scale over the minor tonic chord, soft (~3 s). No drums: the run is over.
            Jingle(JingleKind.RunOver, 4, .1f, .65f, k =>
            {
                var t = JingleShell("run-over", 96f, 2);
                Put(t, "lead2", DegMelody(k, "4:2 3:2 2:2 1:2 0:4 -1:4 0:12", 4, .8f));
                Put(t, "pad", Triad(k, 0, 12, 0, 3, .55f).Concat(Triad(k, 12, 16, -2, 3, .5f)));
                Put(t, "bass", DegMelody(k, "0:12 -2:16", 1, .8f));
                return t;
            }, 1.8f),
            // NEW BEST: a rising fanfare into a high held tonic, octave-doubled, with a crash (~3 s).
            Jingle(JingleKind.NewBest, 5, .1f, .8f, k =>
            {
                var t = JingleShell("new-best", 150f, 2);
                Put(t, "lead", DegMelody(k, "0:2 2:2 4:2 7:4 4:2 7:4 9:2 11:2 14:12", 4, .95f));
                Put(t, "lead2", DegMelody(k, "-:8 4:4 2:2 4:4 6:2 7:12", 4, .75f));
                Put(t, "pad", Triad(k, 0, 8, 0, 3).Concat(Triad(k, 8, 8, 3, 3)).Concat(MajorChord(k, 16, 14, 0, 3)));
                Put(t, "bell", DegMelody(k, "-:16 14:8 18:8", 5, .7f));
                Put(t, "kick", MusicPattern.Steps("X...X...X...X...X", 60));
                Put(t, "crash", MusicPattern.Steps("X...............X", 60));
                return t;
            }, 1.6f),
            // MISSION COMPLETE: the classic three short notes and a long one (Star Fox-style), VI - VII - I chords (~3.4 s).
            Jingle(JingleKind.MissionComplete, 5, .05f, .85f, k =>
            {
                var t = JingleShell("mission-complete", 132f, 2);
                int six = k.Minor ? 8 : 9, seven = k.Minor ? 10 : 11;
                int top = k.TonicPitch(5);
                Put(t, "lead", new[] { new MusicNote(0, 2, top + 7, .9f), new MusicNote(2, 2, top + 7, .9f), new MusicNote(4, 2, top + 7, .9f),
                    new MusicNote(6, 6, top + 12, 1f), new MusicNote(12, 4, top + seven, .9f), new MusicNote(16, 14, top + 12, 1f) });
                Put(t, "lead2", new[] { new MusicNote(6, 6, top + six - 12 + 7, .7f), new MusicNote(16, 14, top + 7, .7f) });
                Put(t, "pad", MajorChord(k, 6, 6, six - 12, 4).Concat(MajorChord(k, 12, 4, seven - 12, 4)).Concat(MajorChord(k, 16, 14, 0, 4)));
                Put(t, "bass", new[] { new MusicNote(6, 6, k.TonicPitch(2) + six, .9f), new MusicNote(12, 4, k.TonicPitch(2) + seven, .9f), new MusicNote(16, 14, k.TonicPitch(2) + 12, 1f) });
                Put(t, "snare", MusicPattern.Steps("X.X.X.X.....X.X.X", 60));
                Put(t, "kick", MusicPattern.Steps("......X.....X...X", 60));
                Put(t, "crash", MusicPattern.Steps("................X", 60));
                return t;
            }, 1.8f),
            // MISSION FAILED: two falling minor phrases, the second a step lower, ending on a hollow fifth (~2.8 s).
            Jingle(JingleKind.MissionFailed, 5, .1f, .7f, k =>
            {
                var t = JingleShell("mission-failed", 100f, 2);
                Put(t, "lead2", DegMelody(k, "4:2 2:2 0:4 3:2 1:2 -1:4 0:16", 4, .8f));
                Put(t, "pad", Triad(k, 0, 8, 0, 3, .55f).Concat(Triad(k, 8, 8, -2, 3, .5f)).Concat(new[] { new MusicNote(16, 16, k.TonicPitch(3), .5f), new MusicNote(16, 16, k.TonicPitch(3) + 7, .45f) }));
                Put(t, "bass", DegMelody(k, "0:8 -2:8 0:16", 1, .8f));
                Put(t, "tom", new[] { new MusicNote(16, 1, 43, .6f) });
                return t;
            }, 1.8f),
            // UNLOCK: a sparkling bell arpeggio up a major seventh chord with a pluck echo (~1.8 s).
            Jingle(JingleKind.Unlock, 3, .45f, .65f, k =>
            {
                var t = JingleShell("unlock", 150f, 1);
                int top = k.TonicPitch(5);
                Put(t, "bell", new[] { 0, 4, 7, 11, 14 }.Select((i, n) => new MusicNote(n, 8 - n, top + i, .85f)));
                Put(t, "pluck", new[] { 0, 4, 7, 11, 14, 19 }.Select((i, n) => new MusicNote(n * 2 + 1, 1, top + i - 12, .6f)));
                Put(t, "pad", MajorChord(k, 4, 10, 0, 4, .45f));
                return t;
            }, 1.2f),
            // ACT COMPLETE: the mission fanfare's big brother: a climbing line over i - VI - VII - I, crash, held chord (~5 s).
            Jingle(JingleKind.ActComplete, 6, .05f, .85f, k =>
            {
                var t = JingleShell("act-complete", 120f, 3);
                int six = k.Minor ? 8 : 9, seven = k.Minor ? 10 : 11;
                Put(t, "pad", Triad(k, 0, 8, 0, 3).Concat(MajorChord(k, 8, 8, six - 12, 4)).Concat(MajorChord(k, 16, 8, seven - 12, 4)).Concat(MajorChord(k, 24, 24, 0, 4)));
                Put(t, "lead", DegMelody(k, "0:2 2:2 4:4 2:2 4:2 5:4", 5, .9f).Concat(
                    new[] { new MusicNote(16, 4, k.TonicPitch(5) + seven, .95f), new MusicNote(20, 4, k.TonicPitch(5) + 11, .95f), new MusicNote(24, 22, k.TonicPitch(6), 1f) }));
                Put(t, "lead2", DegMelody(k, "-:8 2:4 0:4", 5, .7f).Concat(new[] { new MusicNote(24, 22, k.TonicPitch(5) + 7, .75f) }));
                Put(t, "bass", new[] { new MusicNote(0, 8, k.TonicPitch(2), .9f), new MusicNote(8, 8, k.TonicPitch(2) + six, .9f), new MusicNote(16, 8, k.TonicPitch(2) + seven, .9f), new MusicNote(24, 22, k.TonicPitch(2) + 12, 1f) });
                Put(t, "kick", MusicPattern.Steps("X.......X.......X...X...X", 60));
                Put(t, "snare", MusicPattern.Steps("................X.X.X.X.X", 60));
                Put(t, "crash", MusicPattern.Steps("X.......................X", 60));
                Put(t, "bell", DegMelody(k, "-:24 14:12 16:12", 5, .65f));
                return t;
            }, 2.2f),
        };

        /// <summary>Base key the jingles are pre-rendered in (GRID RUN's).</summary>
        public static MusicKey JingleBaseKey => MusicKey.Of("A");

        // ------------------------------------------------------------------ UI sounds

        private static MusicTrack UiShell(string name, SynthPatch patch, IEnumerable<MusicNote> notes, float bpm = 300f)
        {
            var track = new MusicTrack(name) { Bpm = bpm, Bars = 1, DelayMix = 0f, TargetPeak = .89f };
            var layer = MusicLayer.Instrument("ui", patch, 1f);
            layer.Notes.AddRange(notes);
            track.AddLayer(layer);
            return track;
        }

        /// <summary>The UI family's voice: a soft FM blip (one timbre for every menu sound).</summary>
        private static SynthPatch UiBlip(float decay = .09f, float index = 1.1f, float cutoff = 6000f) => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 2f, FmIndex = index, FmIndexDecay = .03f, ExpDecay = true,
            Attack = .002f, Decay = decay, Sustain = 0f, Release = .05f, Cutoff = cutoff,
        };

        private static MusicNote U(int step, string note, int length = 1, float velocity = .85f) => new MusicNote(step, length, MusicPattern.Note(note), velocity);

        /// <summary>
        /// VECTOR's menu sounds: one FM blip voice in A, confirm rises, back falls, locked is a dull low dyad, error a
        /// falling tritone. Move is the quietest and shortest (it is the most frequent). A step is 50 ms.
        /// </summary>
        public static IReadOnlyDictionary<UiSound, UiSoundDefinition> UiSoundDefinitions => new Dictionary<UiSound, UiSoundDefinition>
        {
            [UiSound.Move] = new UiSoundDefinition { Gain = .22f, Jitter = .02f, Build = () => UiShell("ui-move", UiBlip(.035f, .7f), new[] { U(0, "E6") }) },
            [UiSound.Confirm] = new UiSoundDefinition { Gain = .4f, Build = () => UiShell("ui-confirm", UiBlip(), new[] { U(0, "A5"), U(1, "E6", 2) }) },
            [UiSound.Back] = new UiSoundDefinition { Gain = .36f, Build = () => UiShell("ui-back", UiBlip(.08f, .9f, 4000f), new[] { U(0, "E6"), U(1, "A5", 2, .75f) }) },
            [UiSound.Open] = new UiSoundDefinition { Gain = .34f, Build = () => UiShell("ui-open", UiBlip(.07f), new[] { U(0, "A5", 1, .7f), U(1, "C6", 1, .78f), U(2, "E6", 2) }, 400f) },
            [UiSound.Close] = new UiSoundDefinition { Gain = .32f, Build = () => UiShell("ui-close", UiBlip(.07f, .9f, 4500f), new[] { U(0, "E6", 1, .8f), U(1, "C6", 1, .75f), U(2, "A5", 2, .7f) }, 400f) },
            [UiSound.Tab] = new UiSoundDefinition { Gain = .32f, Build = () => UiShell("ui-tab", UiBlip(.05f, 1.4f), new[] { U(0, "D6", 1, .8f), U(1, "D6", 1, .6f) }, 480f) },
            // Toggle / slider: the value moves the pitch (right / up = higher), about two semitones each way.
            [UiSound.Toggle] = new UiSoundDefinition { Gain = .34f, ValuePitch = .17f, Build = () => UiShell("ui-toggle", UiBlip(.06f, 1.2f), new[] { U(0, "B5") }) },
            [UiSound.Equip] = new UiSoundDefinition { Gain = .42f, Build = () => UiShell("ui-equip", UiBlip(.12f), new[] { U(0, "A5"), U(0, "E6", 1, .7f), U(2, "A6", 2, .8f) }) },
            [UiSound.Purchase] = new UiSoundDefinition { Gain = .45f, Build = () => UiShell("ui-purchase", UiBlip(.18f, 1.6f), new[] { U(0, "B5", 1, .8f), U(1, "E6", 3), U(3, "B6", 3, .6f) }) },
            [UiSound.Locked] = new UiSoundDefinition { Gain = .42f, Build = () => UiShell("ui-locked", new SynthPatch
                {
                    Wave = SynthWave.Square, Attack = .002f, Decay = .09f, Sustain = 0f, Release = .05f, Cutoff = 700f, Resonance = .1f
                }, new[] { U(0, "A3", 2), U(0, "Bb3", 2, .7f) }) },
            [UiSound.Error] = new UiSoundDefinition { Gain = .42f, Build = () => UiShell("ui-error", new SynthPatch
                {
                    Wave = SynthWave.Saw, Attack = .002f, Decay = .1f, Sustain = .2f, Release = .06f, Cutoff = 1100f, Resonance = .2f
                }, new[] { U(0, "E4", 2), U(2, "Bb3", 3) }) },
        };
    }
}
