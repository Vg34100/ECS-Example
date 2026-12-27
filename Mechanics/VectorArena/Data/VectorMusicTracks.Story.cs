using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 Story themes (2026-12-27): one per act, like Star Fox's per-planet themes. Missions play their act's
    /// theme (boss fights switch to the boss family's theme). Each has core/drive/peak stems and the 7 reactive layers.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string Act1 = "act1", Act2 = "act2", Act3 = "act3";

        /// <summary>
        /// ACT I "FIRST LIGHT": G major, 120 BPM, 24 bars (48 s). The hopeful one: a marching snare, bright major pad,
        /// a heroic two-voice lead (saw over triangle a third below), resolving through C and D back to G.
        /// </summary>
        public static MusicTrack CreateAct1()
        {
            var track = new MusicTrack(Act1) { Bpm = 120f, Bars = 24, DelayBeats = .75f, DelayFeedback = .35f, DelayMix = .45f, DelayTone = 3400f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "G", "D", "Em", "C", "G", "D", "C", "D"),
                ChordLoop(8, "Em", "C", "G", "D", "Em", "C", "Am", "D"),
                ChordLoop(8, "C", "D", "Bm", "Em", "C", "D", "Dsus4", "D"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("G", MusicHarmony.Major, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X.......X.x.....", bars), .4f, core));
            track.AddLayer(Drum("march", DrumSound.Snare, EveryBar("....X..o....X.oo", bars), .7f, core));
            track.AddLayer(Synth("bass", PluckBass(420f, 1400f, .15f), Bass(chords, Bar, "R.R.R.5.R.R.O.5.", 1), .5f, core, pump: .25f));
            track.AddLayer(Synth("pad", WarmPad(2600f, .3f), Pad(chords, Bar, 3, .7f), .24f, core, delay: .06f, pump: .35f));

            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", bars), .22f, drive, pan: .2f));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x...", bars), .26f, drive));
            track.AddLayer(Synth("bells", new SynthPatch
                {
                    Model = SynthModel.Fm, FmRatio = 3.5f, FmIndex = 1.6f, FmIndexDecay = .08f, ExpDecay = true,
                    Attack = .001f, Decay = .6f, Sustain = 0f, Release = .3f, Cutoff = 7000f,
                }, Arp(chords, Bar, 4, new[] { 2, 1, 3, 1 }, 5, 2, .55f), .12f, drive, pan: -.3f, delay: .45f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = ".oxo.oxo.oxo.oxx", ArpOrder = new[] { 0, 1, 2, 1, 3, 2, 1, 2 }, ArpRate = 2, ArpOctave = 4, ArpPulseWidth = .35f, ArpCutoff = 2000f,
                Pulse = "R.rR.rR.5.rR.rO.", StabSteps = new[] { 2, 6, 10 }, DroneLow = "G1", DroneHigh = "D2", ShimmerOctave = 5,
                Toms = new[] { (12, 50), (14, 45) },
            });

            string hook =
                "D5:4 G5:4 F#5:2 E5:2 D5:4 | A4:4 D5:4 F#5:8 | G5:4 E5:4 B4:4 E5:4 | C5:6 D5:2 E5:8 | " +
                "D5:4 G5:4 F#5:2 E5:2 D5:4 | A5:4 F#5:4 D5:8 | E5:4 G5:4 C6:4 B5:4 | A5:12 -:4 | " +
                "B5:8 G5:8 | C6:8 G5:8 | B5:6 A5:2 G5:8 | F#5:8 A5:8 | B5:6 C6:2 D6:8 | E6:8 C6:8 | A5:4 B5:4 C6:4 E6:4 | D6:12 -:4 | " +
                "E6:6 D6:2 C6:8 | F#6:4 E6:4 D6:8 | D6:4 B5:4 F#5:8 | G5:4 B5:4 E6:8 | E6:6 D6:2 C6:8 | D6:4 E6:4 F#6:8 | D6:8 C6:4 A5:4 | A5:12 -:4";
            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 2700f), Melody(hook, 0, 2, .82f), .32f, peak, delay: .28f));
            // The harmony voice: the same line a diatonic third below, softer (a two-ship formation).
            track.AddLayer(Synth("lead2", Lead(SynthWave.Triangle, 2200f),
                Velocity(TransposeInScale(Melody(hook, 0, 2, .82f), -2, "G", MusicHarmony.Major), .7f), .2f, peak, pan: .25f, delay: .3f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16), .2f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }

        /// <summary>
        /// ACT II "DARK SECTOR": B minor, 104 BPM, 16 bars (~36.9 s). Half-time and wary: a slow tom-and-kick groove,
        /// a sub bass that slides between roots, a ping-ponging delay arpeggio and a lonely triangle melody; the peak
        /// stem adds a gritty saw counter-line.
        /// </summary>
        public static MusicTrack CreateAct2()
        {
            var track = new MusicTrack(Act2) { Bpm = 104f, Bars = 16, DelayBeats = .75f, DelayFeedback = .48f, DelayMix = .55f, DelayTone = 2400f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Bm", "Bm", "G", "G", "Em", "Em", "F#", "F#"),
                ChordLoop(8, "Bm", "D", "G", "Em", "Bm", "G", "F#sus4", "F#"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("B", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X......x..X.....", bars), .42f, core));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("........X.......", bars), .8f, core));
            track.AddLayer(Synth("sub", new SynthPatch { Wave = SynthWave.Triangle, SubOctave = .4f, Attack = .01f, Decay = .3f, Sustain = .8f, Release = .25f, Cutoff = 600f },
                Bass(chords, Bar, "R-------R---5---", 1), .45f, core));
            track.AddLayer(Synth("pad", WarmPad(900f, .8f), Pad(chords, Bar, 3, .7f), .26f, core, delay: .1f));
            track.AddLayer(Synth("echo-arp", ArpPluck(.3f, 1300f), Arp(chords, Bar, 3, new[] { 0, 2, 1, 4, 2, 3 }, 4, 1, .6f), .16f, core, pan: .3f, delay: .6f));

            track.AddLayer(Drum("shaker", DrumSound.Shaker, EveryBar("x.o.x.o.x.o.x.oo", bars), .3f, drive, pan: -.25f));
            track.AddLayer(Drum("rim", DrumSound.Rim, EveryBar("...o.....o....o.", bars), .32f, drive, pan: .2f));
            track.AddLayer(Synth("melody", new SynthPatch
                {
                    Wave = SynthWave.Triangle, Voices = 2, DetuneCents = 5f, StereoSpread = .3f,
                    Attack = .03f, Decay = .4f, Sustain = .75f, Release = .5f, Cutoff = 3000f,
                    VibratoRate = 5f, VibratoCents = 12f, VibratoDelay = .3f
                },
                Melody("F#5:8 D5:4 B4:4 | C#5:12 -:4 | D5:6 E5:2 F#5:8 | G5:8 F#5:4 E5:4 | E5:6 D5:2 B4:8 | G4:8 B4:8 | A#4:6 C#5:2 F#5:8 | F#5:12 -:4 | " +
                       "B5:8 A5:4 F#5:4 | A5:8 F#5:8 | G5:6 F#5:2 D5:8 | E5:8 B4:8 | F#5:6 E5:2 D5:4 B4:4 | D5:8 E5:8 | C#5:16 | A#4:12 -:4", 0, 2, .78f),
                .3f, drive, pan: -.1f, delay: .45f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = "..o...o...o.o.o.", ArpOrder = new[] { 0, 2, 4, 2, 1, 3 }, ArpRate = 2, ArpOctave = 5, ArpPulseWidth = .2f, ArpCutoff = 1400f,
                Pulse = "R..rR..rO..rR.5r", StabSteps = new[] { 4, 12 }, DroneLow = "B1", DroneHigh = "F#2", ShimmerOctave = 6,
                Toms = new[] { (10, 47), (14, 42) },
            });

            track.AddLayer(Synth("grit", Lead(SynthWave.Saw, 1500f), Melody(
                "B4:4 D5:4 F#5:8 | E5:4 C#5:4 F#4:8 | G4:4 B4:4 D5:8 | E5:8 B4:8 | G4:4 B4:4 E5:8 | F#5:8 E5:8 | C#5:4 E5:4 A#4:8 | F#4:16 | " +
                "D5:4 F#5:4 B5:8 | A5:4 F#5:4 D5:8 | B4:4 D5:4 G5:8 | E5:16 | D5:4 F#5:4 B5:8 | G5:4 B4:4 G4:8 | B4:8 C#5:8 | C#5:12 -:4", 0, 2, .7f),
                .2f, peak, pan: .2f, delay: .35f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8), .18f, peak));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15), .45f, peak));
            return track;
        }

        /// <summary>
        /// ACT III "THE CHORUS": C# minor, 128 BPM, 24 bars (45 s). Urgent: a pumping choir pad (the Chorus is always
        /// singing), an off-beat octave bass, a pulse lead built on a falling four-note motif that THE CHORUS boss theme
        /// also uses.
        /// </summary>
        public static MusicTrack CreateAct3()
        {
            var track = new MusicTrack(Act3) { Bpm = 128f, Bars = 24, DelayBeats = .75f, DelayFeedback = .38f, DelayMix = .45f, DelayTone = 3200f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "C#m", "A", "E", "B", "C#m", "A", "F#m", "G#"),
                ChordLoop(8, "A", "B", "G#m", "C#m", "A", "B", "G#", "G#"),
                ChordLoop(8, "F#m", "A", "C#m", "B", "F#m", "A", "G#sus4", "G#"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("C#", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X...", bars), .38f, core));
            track.AddLayer(Drum("offhat", DrumSound.ClosedHat, EveryBar("..x...x...x...x.", bars), .42f, core, pan: .2f));
            track.AddLayer(Synth("bass", PluckBass(340f, 1500f, .3f), Bass(chords, Bar, ".R.O.R.O.R.O.R5O", 1), .5f, core, pump: .35f));
            track.AddLayer(Synth("choir", ChoirPad(1800f), Pad(chords, Bar, 4, .7f), .24f, core, delay: .1f, pump: .55f));

            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X...", bars), 1f, drive));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x..o", bars), .26f, drive));
            track.AddLayer(Synth("motif", ArpPluck(.25f, 1600f), Repeat(Melody("G#5:2 E5:2 C#5:2 B4:2 -:8"), Bar, bars), .14f, drive, pan: -.3f, delay: .5f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = ".o.x.o.x.o.x.oxx", ArpOrder = new[] { 0, 1, 2, 3, 2, 1 }, ArpRate = 1, ArpOctave = 4, ArpPulseWidth = .3f, ArpCutoff = 1600f,
                Pulse = "rRoRrR5RrRoRrROR", StabSteps = new[] { 2, 7, 12 }, DroneLow = "C#2", DroneHigh = "G#2", ShimmerOctave = 5,
                Toms = new[] { (11, 49), (14, 44) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Pulse, 2600f), Melody(
                "G#5:4 E5:4 C#5:4 B4:4 | C#5:4 E5:4 A5:8 | G#5:4 E5:4 B4:8 | D#5:8 F#5:8 | G#5:4 E5:4 C#5:4 B4:4 | C#5:4 E5:4 A5:4 C#6:4 | B5:4 A5:4 F#5:8 | B#4:8 D#5:8 | " +
                "E5:8 C#5:8 | F#5:8 D#5:8 | G#5:6 F#5:2 E5:8 | G#5:12 -:4 | A5:8 E5:8 | B5:8 F#5:8 | C#6:8 B#5:8 | G#5:12 -:4 | " +
                "A5:4 F#5:4 C#5:8 | C#6:4 A5:4 E5:8 | E5:4 G#5:4 C#6:8 | B5:4 F#5:4 D#5:8 | A5:4 C#6:4 F#6:8 | E6:4 C#6:4 A5:8 | G#5:16 | B#5:8 D#6:8", 0, 2, .82f),
                .3f, peak, delay: .3f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16), .2f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }
    }
}
