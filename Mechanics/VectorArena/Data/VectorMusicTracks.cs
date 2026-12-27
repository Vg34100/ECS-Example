using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// VECTOR's procedural soundtrack, written as data for the shared music mechanic (Mechanics/Audio/Music).
    /// Three synthwave loops: HOME (calm), ARCADE (driving, three intensity stems), BOSS (heavy, a "rage" stem
    /// that rises as the boss loses health).
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string Home = "home", Combat = "combat", Boss = "boss";
        /// <summary>Presence keys of GRID RUN's reactive layers (see <see cref="VectorReactiveMusic"/>).</summary>
        /// <summary>Extra gain of all reactive layers when reactive music is on (+5 dB).</summary>
        public const float ReactiveLayerBoost = 1.778f;
        public const string ReactivePulse = "pulse", ReactiveHats = "hats", ReactiveArp = "arp", ReactiveStabs = "stabs",
            ReactiveDrone = "drone", ReactiveShimmer = "shimmer", ReactiveToms = "toms";
        private const int Bar = 16; // 16th-note steps per 4/4 bar

        private static IReadOnlyList<MusicTrack> _all;
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateHome(), CreateCombat(), CreateBoss() };

        /// <summary>Arcade intensity 0..1: rises with the wave and with how crowded the arena is.</summary>
        public static float CombatIntensity(int wave, int enemiesAlive)
        {
            float waveFactor = .06f * Math.Max(0, wave - 1);
            float crowd = Math.Min(.35f, .03f * Math.Max(0, enemiesAlive));
            return Math.Clamp(.2f + waveFactor + crowd, 0f, 1f);
        }

        /// <summary>Boss intensity 0..1: the share of the boss's health already taken.</summary>
        public static float BossIntensity(float healthFraction) => Math.Clamp(1f - healthFraction, 0f, 1f);

        public static IReadOnlyList<MusicShowcaseRender> Showcase()
        {
            var home = All[0]; var combat = All[1]; var boss = All[2];
            return new[]
            {
                MusicShowcaseRender.Loop("vector-home.wav", home, 0f),
                MusicShowcaseRender.Loop("vector-arcade-low.wav", combat, .2f),
                MusicShowcaseRender.Loop("vector-arcade-high.wav", combat, 1f),
                MusicShowcaseRender.Loop("vector-boss.wav", boss, 1f),
                new MusicShowcaseRender
                {
                    // What a run sounds like: menu, a run whose intensity climbs, a boss that gets hurt, back home.
                    FileName = "vector-transitions.wav", Seconds = 100,
                    Cues = new[]
                    {
                        new MusicCue(0, Home, 0f),
                        new MusicCue(12, Combat, .2f), new MusicCue(26, Combat, .4f), new MusicCue(40, Combat, .7f), new MusicCue(52, Combat, 1f),
                        new MusicCue(62, Boss, .1f), new MusicCue(76, Boss, .8f),
                        new MusicCue(90, Home, 0f),
                    }
                },
                // Reactive music A/B: the same scripted fight (VectorReactiveMusic.ShowcaseFight) with it on and off.
                VectorReactiveMusic.ShowcaseRender("vector-reactive-on.wav", reactive: true),
                VectorReactiveMusic.ShowcaseRender("vector-reactive-off.wav", reactive: false),
                VectorReactiveMusic.LayersRender("vector-reactive-layers.wav"),
            };
        }

        // ------------------------------------------------------------------ patches

        private static SynthPatch WarmPad(float cutoff, float attack) => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 5, DetuneCents = 14f, StereoSpread = .85f,
            Attack = attack, Decay = .5f, Sustain = .85f, Release = 1.2f, Cutoff = cutoff, Resonance = .1f, Gain = 1f
        };

        private static SynthPatch PluckBass(float cutoff, float envelope, float drive) => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 2, DetuneCents = 7f, SubOctave = .55f,
            Attack = .003f, Decay = .14f, Sustain = .35f, Release = .06f,
            Cutoff = cutoff, CutoffEnv = envelope, FilterDecay = .09f, Resonance = .35f, Drive = drive
        };

        private static SynthPatch ArpPluck(float pulseWidth, float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Pulse, PulseWidth = pulseWidth, Voices = 1,
            Attack = .003f, Decay = .16f, Sustain = 0f, Release = .1f,
            Cutoff = cutoff, CutoffEnv = 3200f, FilterDecay = .07f, Resonance = .25f
        };

        private static SynthPatch Lead(SynthWave wave, float cutoff) => new SynthPatch
        {
            Wave = wave, Voices = 3, DetuneCents = 9f, StereoSpread = .35f,
            Attack = .012f, Decay = .3f, Sustain = .72f, Release = .22f,
            Cutoff = cutoff, CutoffEnv = 1600f, FilterDecay = .25f, Resonance = .15f,
            VibratoRate = 5.5f, VibratoCents = 14f, VibratoDelay = .22f
        };

        private static MusicLayer Drum(string name, DrumSound sound, IEnumerable<MusicNote> notes, float gain, int stem = 0, float pan = 0f)
        {
            var layer = new MusicLayer(name, stem) { Drum = sound, Gain = gain, Pan = pan };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static MusicLayer Synth(string name, SynthPatch patch, IEnumerable<MusicNote> notes, float gain, int stem = 0,
            float pan = 0f, float delay = 0f, float pump = 0f)
        {
            var layer = new MusicLayer(name, stem) { Patch = patch, Gain = gain, Pan = pan, DelaySend = delay, Pump = pump };
            layer.Notes.AddRange(notes);
            return layer;
        }

        /// <summary>The same one-bar step pattern in every bar.</summary>
        private static List<MusicNote> EveryBar(string pattern, int bars, int pitch = 60) => Repeat(Steps(pattern, pitch), Bar, bars);

        /// <summary>A one-bar step pattern placed only in the listed (0-based) bars.</summary>
        private static List<MusicNote> InBars(string pattern, IEnumerable<int> bars, int pitch = 60) =>
            bars.SelectMany(b => Steps(pattern, pitch, b * Bar)).ToList();

        // ------------------------------------------------------------------ HOME

        /// <summary>
        /// HOME / "STANDBY": D minor, 84 BPM, 16 bars (~45.7 s). Wide slow pad, sub bass and a delayed pulse
        /// arpeggio; the second half adds a soft beat and a triangle melody that resolves through A major back to Dm.
        /// </summary>
        public static MusicTrack CreateHome()
        {
            var track = new MusicTrack(Home) { Bpm = 84f, Bars = 16, DelayBeats = .75f, DelayFeedback = .42f, DelayMix = .55f, DelayTone = 2600f, TargetPeak = .85f };
            var chords = Concat(
                ChordLoop(8, "Dm9", "Dm9", "Bbmaj7", "Bbmaj7", "Fmaj7", "Fmaj7", "Cadd9/E", "Cadd9/E"),
                ChordLoop(8, "Gm7", "Gm7", "Bbmaj7", "Bbmaj7", "Dm9", "Dm9", "Asus4", "A"));

            track.AddLayer(Synth("pad", WarmPad(1100f, 1.1f), Pad(chords, Bar, 3, .7f), .26f, delay: .08f));
            track.AddLayer(Synth("sub", new SynthPatch { Wave = SynthWave.Triangle, Attack = .02f, Decay = .3f, Sustain = .8f, Release = .3f, Cutoff = 520f },
                Bass(chords, Bar, "R-------R-----5-", 2), .33f));
            track.AddLayer(Synth("arp", new SynthPatch
                {
                    Wave = SynthWave.Pulse, PulseWidth = .3f, Attack = .004f, Decay = .38f, Sustain = 0f, Release = .3f,
                    Cutoff = 1700f, CutoffEnv = 1800f, FilterDecay = .15f
                },
                Arp(chords, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 4, 2, .62f), .24f, pan: .2f, delay: .5f));

            // Second half: a gentle pulse and the melody.
            var secondHalf = Enumerable.Range(8, 8).ToList();
            track.AddLayer(Drum("kick", DrumSound.Kick, InBars("X.......x.......", secondHalf), .4f));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, InBars("..x...x...x...x.", secondHalf), .45f, pan: -.25f));
            track.AddLayer(Drum("clap", DrumSound.Clap, InBars("............o...", secondHalf), .7f));
            track.AddLayer(Synth("melody", new SynthPatch
                {
                    Wave = SynthWave.Triangle, Voices = 2, DetuneCents = 5f, StereoSpread = .3f,
                    Attack = .03f, Decay = .4f, Sustain = .75f, Release = .5f, Cutoff = 3200f,
                    VibratoRate = 5f, VibratoCents = 10f, VibratoDelay = .3f
                },
                Melody("D5:6 C5:2 Bb4:8 | A4:4 Bb4:4 C5:8 | D5:8 F5:4 E5:4 | D5:12 -:4 | " +
                       "A5:6 G5:2 F5:8 | E5:4 F5:4 E5:4 D5:4 | E5:8 D5:8 | C#5:12 -:4", 8 * Bar, 2, .8f),
                .5f, pan: -.1f, delay: .4f));
            return track;
        }

        // ------------------------------------------------------------------ ARCADE

        /// <summary>
        /// ARCADE / "GRID RUN": A minor, 128 BPM, 24 bars (45 s). Sections A (Am F C G), B (F G Em Am F G E E, the E major
        /// pulls back home), C (the hook again, ending Esus4 E into bar 1).
        /// Stems: core (four-on-the-floor, offbeat hats, octave bass, pumping pad) -> drive (snare/clap, 16th hats,
        /// pulse arpeggio) from intensity .25 -> peak (saw lead hook, crashes, tom fills) from .6.
        /// Reactive music (2026-12-04): 16th hats and the arpeggio became presence stems, plus five new ones (pulse,
        /// stabs, drone, shimmer, bomber toms); the living enemies drive them (<see cref="VectorReactiveMusic"/>).
        /// With reactive music off, hats/arp follow intensity as before and the new stems stay silent.
        /// </summary>
        public static MusicTrack CreateCombat()
        {
            var track = new MusicTrack(Combat)
            {
                Bpm = 128f, Bars = 24, DelayBeats = .75f, DelayFeedback = .33f, DelayMix = .45f, DelayTone = 3400f, TargetPeak = .89f
            };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("drive", .25f, .45f));
            track.Stems.Add(new MusicStem("peak", .6f, .8f));
            const int core = 0, drive = 1, peak = 2;

            var chords = Concat(
                ChordLoop(8, "Am", "F", "C", "G"),
                ChordLoop(8, "F", "G", "Em", "Am", "F", "G", "E", "E"),
                ChordLoop(8, "Am", "F", "C", "G", "F", "G", "Esus4", "E"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("A", MusicHarmony.NaturalMinor, chords);

            // Core.
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X...", bars), .38f, core));
            track.AddLayer(Drum("offhat", DrumSound.ClosedHat, EveryBar("..x...x...x...x.", bars), .45f, core, pan: .2f));
            track.AddLayer(Synth("bass", PluckBass(320f, 1500f, .2f), Bass(chords, Bar, "R.RO R.RO R.RO R.RO", 1), .5f, core, pump: .35f));
            track.AddLayer(Synth("pad", WarmPad(2200f, .2f), Pad(chords, Bar, 3, .7f), .25f, core, delay: .05f, pump: .6f));

            // Drive.
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X...", bars), 1f, drive));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x...", bars), .28f, drive));

            // Reactive layers (VectorReactiveMusic maps enemy roles to these keys). "hats" and "arp" were part of
            // the drive stem: with reactive music off they still fade in with intensity exactly as before.
            // +4 dB when enemies drive it (it is the quietest stem); unchanged with reactive music off.
            track.Stems.Add(MusicStem.Presence("hats", ReactiveHats, .25f, .45f)); track.Stems[^1].PresenceGain = 1.585f;
            track.Stems.Add(MusicStem.Presence("arp", ReactiveArp, .25f, .45f));
            track.Stems.Add(MusicStem.Presence("pulse", ReactivePulse));
            track.Stems.Add(MusicStem.Presence("stabs", ReactiveStabs));
            track.Stems.Add(MusicStem.Presence("drone", ReactiveDrone));
            track.Stems.Add(MusicStem.Presence("shimmer", ReactiveShimmer));
            track.Stems.Add(MusicStem.Presence("toms", ReactiveToms));
            // Reactive mode only: every layer +5 dB so the idea is audible over the core loop (fallback unchanged).
            foreach (var stem in track.Stems) if (stem.PresenceKey != null) stem.PresenceGain *= ReactiveLayerBoost;
            int hats = track.StemIndex("hats"), arp = track.StemIndex("arp"), pulse = track.StemIndex("pulse"), stabs = track.StemIndex("stabs"),
                drone = track.StemIndex("drone"), shimmer = track.StemIndex("shimmer"), toms = track.StemIndex("toms");
            track.AddLayer(Drum("hats16", DrumSound.ClosedHat, EveryBar(".o.o.o.o.o.o.o.o", bars), .38f, hats, pan: -.3f));
            track.AddLayer(Synth("arp", ArpPluck(.25f, 1500f), Arp(chords, Bar, 1, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 4, 1, .7f),
                .17f, arp, pan: .25f, delay: .3f));
            // Swarm: a muted 16th pulse an octave over the bass, pumping with the kick.
            track.AddLayer(Synth("pulse", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 2, DetuneCents = 6f, StereoSpread = .4f,
                    Attack = .002f, Decay = .07f, Sustain = 0f, Release = .04f,
                    Cutoff = 700f, CutoffEnv = 1400f, FilterDecay = .05f, Resonance = .3f
                },
                Bass(chords, Bar, "rRrRoRrR5RrRoR5R", 3), .55f, pulse, pump: .55f));
            // Heavies: offbeat chord stabs with a dotted echo.
            track.AddLayer(Synth("stabs", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 3, DetuneCents = 12f, StereoSpread = .6f,
                    Attack = .003f, Decay = .16f, Sustain = 0f, Release = .12f,
                    Cutoff = 900f, CutoffEnv = 2600f, FilterDecay = .09f, Resonance = .2f
                },
                Enumerable.Range(0, bars).SelectMany(b => new[] { 2, 7, 10 }.SelectMany(step =>
                    Chord(chords[b], 4).Select(p => new MusicNote(b * Bar + step, 1, p, step == 2 ? .9f : .7f)))),
                .3f, stabs, delay: .35f));
            // Sweeper: a low pedal (A + E) that sits under every chord, slowly filtered.
            track.AddLayer(Synth("drone", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 3, DetuneCents = 9f, StereoSpread = .7f,
                    Attack = .8f, Decay = .5f, Sustain = .9f, Release = 1f, Cutoff = 380f, Resonance = .35f,
                    VibratoRate = .25f, VibratoCents = 6f
                },
                new[] { 0, 8, 16 }.SelectMany(b => new[] { new MusicNote(b * Bar, 8 * Bar, Note("A1"), .9f), new MusicNote(b * Bar, 8 * Bar, Note("E2"), .6f) }),
                .18f, drone));
            // Shielders/Warders: a high, airy pad two octaves over the main one.
            track.AddLayer(Synth("shimmer", new SynthPatch
                {
                    Wave = SynthWave.Triangle, Voices = 3, DetuneCents = 8f, StereoSpread = .9f,
                    Attack = .6f, Decay = .4f, Sustain = .8f, Release = .9f, Cutoff = 5000f,
                    VibratoRate = 4.5f, VibratoCents = 8f, VibratoDelay = .4f
                },
                Pad(chords, Bar, 5, .6f), .14f, shimmer, delay: .5f));
            // Bombers: a falling tom pair at the end of every bar (the fuse ticking).
            track.AddLayer(Drum("bomber-toms", DrumSound.Tom,
                Enumerable.Range(0, bars).SelectMany(b => new[] { new MusicNote(b * Bar + 11, 1, 50, .7f), new MusicNote(b * Bar + 14, 1, 45, .9f) }),
                .4f, toms, pan: .15f));

            // Peak.
            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 2600f), Melody(
                // A: the hook, then its answer.
                "A4:3 C5:3 E5:2 D5:2 C5:2 B4:2 C5:2 | A4:6 -:2 F4:2 G4:2 A4:2 C5:2 | G4:3 C5:3 E5:2 G5:4 E5:2 D5:2 | D5:8 B4:4 -:4 | " +
                "A4:3 C5:3 E5:2 D5:2 C5:2 B4:2 C5:2 | A4:4 C5:4 F5:4 E5:4 | E5:3 D5:3 C5:2 G4:4 C5:4 | B4:6 C5:2 D5:8 | " +
                // B: long lines over F G Em Am F G E E.
                "C5:8 A4:8 | B4:8 D5:8 | E5:12 D5:4 | C5:8 E5:8 | F5:8 E5:4 C5:4 | D5:8 B4:8 | G#4:8 B4:8 | E5:12 -:4 | " +
                // C: hook, then a climb into the turnaround.
                "A4:3 C5:3 E5:2 D5:2 C5:2 B4:2 C5:2 | A4:6 -:2 F4:2 G4:2 A4:2 C5:2 | G4:3 C5:3 E5:2 G5:4 E5:2 D5:2 | D5:8 B4:4 -:4 | " +
                "A5:4 G5:4 F5:4 E5:4 | D5:4 E5:4 G5:8 | E5:8 A4:8 | G#4:8 B4:4 E5:4", 0, 2, .82f),
                .42f, peak, delay: .28f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Steps("X", 60, 0).Concat(Steps("X", 60, 8 * Bar)).Concat(Steps("X", 60, 16 * Bar)), .22f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom,
                new[] { 7, 15, 23 }.SelectMany(b => new[]
                {
                    new MusicNote(b * Bar + 12, 1, 55, .8f), new MusicNote(b * Bar + 13, 1, 52, .8f),
                    new MusicNote(b * Bar + 14, 1, 48, .9f), new MusicNote(b * Bar + 15, 1, 45, 1f)
                }), .45f, peak));
            return track;
        }

        // ------------------------------------------------------------------ BOSS

        /// <summary>
        /// BOSS / "OVERSEER": E minor with Phrygian F and a B major dominant, 140 BPM, 24 bars (~41 s).
        /// Core: driving kick, backbeat snare, 8th hats, distorted galloping bass, dark pad, a pulse ostinato.
        /// Rage stem (fades in as the boss loses 30-60% of its health): screaming square lead, 16th arp, crashes, claps.
        /// </summary>
        public static MusicTrack CreateBoss()
        {
            var track = new MusicTrack(Boss) { Bpm = 140f, Bars = 24, DelayBeats = .5f, DelayFeedback = .3f, DelayMix = .4f, DelayTone = 3000f, TargetPeak = .89f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("rage", .3f, .6f));
            const int core = 0, rage = 1;

            var chords = Concat(
                ChordLoop(8, "Em", "Em", "F", "Em", "Em", "Em", "C", "B"),
                ChordLoop(8, "Am", "Am", "Em", "Em", "C", "D", "B", "B"),
                ChordLoop(8, "Em", "F", "Em", "F", "C", "D", "B", "B"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("E", MusicHarmony.Phrygian, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X.x.", bars), .36f, core));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X...", bars), 1f, core));
            track.AddLayer(Drum("hats", DrumSound.ClosedHat, EveryBar("x.X.x.X.x.X.x.X.", bars), .21f, core, pan: .25f));
            track.AddLayer(Synth("bass", PluckBass(420f, 1300f, .55f), Bass(chords, Bar, "R.RR R.RR R.RR O.5.", 1), .48f, core));
            track.AddLayer(Synth("pad", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 4, DetuneCents = 18f, StereoSpread = .9f,
                    Attack = .5f, Decay = .5f, Sustain = .85f, Release = .9f, Cutoff = 850f, Resonance = .2f
                }, Pad(chords, Bar, 3, .7f), .2f, core, delay: .05f));
            track.AddLayer(Synth("ostinato", ArpPluck(.12f, 1100f), Arp(chords, Bar, 2, new[] { 0, 1, 0, 2, 0, 1, 3, 2 }, 3, 1, .7f),
                .2f, core, pan: -.25f, delay: .2f));

            track.AddLayer(Synth("lead", Lead(SynthWave.Square, 2200f), Melody(
                "E5:4 B4:4 F5:6 E5:2 | D5:4 E5:4 G5:4 F#5:4 | F5:8 A5:4 G5:4 | E5:12 -:4 | " +
                "B5:4 A5:2 G5:2 F#5:4 E5:4 | G5:4 F#5:4 E5:4 D5:4 | E5:8 G5:8 | F#5:8 D#5:8 | " +
                "A5:8 E5:8 | C6:4 B5:4 A5:8 | G5:8 B5:8 | E5:16 | G5:4 E5:4 C5:8 | F#5:4 A5:4 D6:8 | D#6:8 B5:8 | F#5:12 -:4 | " +
                "E5:4 B4:4 F5:6 E5:2 | F5:4 C5:4 A5:8 | G5:4 F#5:4 E5:8 | A5:4 G5:4 F5:8 | E5:4 G5:4 C6:8 | D6:4 C6:4 A5:8 | B5:16 | D#6:8 F#5:8",
                0, 2, .82f), .26f, rage, delay: .25f));
            track.AddLayer(Synth("arp", ArpPluck(.3f, 1800f), Arp(chords, Bar, 1, new[] { 0, 1, 2, 3, 2, 1 }, 4, 1, .65f),
                .13f, rage, pan: .3f, delay: .2f));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x..o", bars), .28f, rage));
            track.AddLayer(Drum("crash", DrumSound.Crash, new[] { 0, 8, 16 }.SelectMany(b => Steps("X", 60, b * Bar)), .2f, rage, pan: .2f));
            return track;
        }
    }
}
