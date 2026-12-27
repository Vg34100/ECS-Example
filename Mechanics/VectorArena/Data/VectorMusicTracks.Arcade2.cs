using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 Arcade rotation (2026-12-27): after each boss the run moves to the next track (GRID RUN first, then
    /// NEON DRIVE, OVERCLOCK, REDLINE, looping). Each has core/drive/peak intensity stems and the 7 reactive layers.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string Neon = "neon", Overclock = "overclock", Redline = "redline";

        /// <summary>
        /// NEON DRIVE: F# minor, 132 BPM, 24 bars (~43.6 s). Bright and bouncy: offbeat octave bass, a square lead that
        /// answers itself, a major lift in the middle section (D A E) before falling back to F#m.
        /// </summary>
        public static MusicTrack CreateNeon()
        {
            var track = new MusicTrack(Neon) { Bpm = 132f, Bars = 24, DelayBeats = .75f, DelayFeedback = .36f, DelayMix = .45f, DelayTone = 3600f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "F#m", "D", "A", "E", "F#m", "D", "A", "C#m"),
                ChordLoop(8, "D", "E", "C#m", "F#m", "D", "E", "C#", "C#"),
                ChordLoop(8, "F#m", "D", "A", "E", "Bm", "D", "C#sus4", "C#"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("F#", MusicHarmony.NaturalMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X...", bars), .38f, core));
            track.AddLayer(Drum("offhat", DrumSound.OpenHat, EveryBar("..x...x...x...x.", bars), .22f, core, pan: .2f));
            track.AddLayer(Synth("bass", PluckBass(360f, 1700f, .25f), Bass(chords, Bar, ".O.O.O.O.O.O.O5O", 1), .48f, core, pump: .4f));
            track.AddLayer(Synth("pad", WarmPad(2400f, .15f), Pad(chords, Bar, 3, .65f), .22f, core, delay: .05f, pump: .6f));

            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X..o", bars), .9f, drive));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x...", bars), .25f, drive));
            track.AddLayer(Synth("counter", ArpPluck(.5f, 2200f), Arp(chords, Bar, 2, new[] { 2, 0, 1, 0, 2, 0, 3, 0 }, 4, 1, .6f), .14f, drive, pan: -.3f, delay: .35f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = "x.ox.ox.x.ox.oxo", ArpOrder = new[] { 0, 2, 1, 3, 2, 4, 3, 1 }, ArpOctave = 5, ArpPulseWidth = .4f, ArpCutoff = 1900f,
                Pulse = "RrOrRrOr5rOrRrOr", StabSteps = new[] { 3, 6, 11 }, DroneLow = "F#1", DroneHigh = "C#2", ShimmerOctave = 5,
                Toms = new[] { (10, 52), (13, 47) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Square, 2800f), Melody(
                "F#5:2 A5:2 C#6:4 B5:2 A5:2 G#5:4 | A5:2 F#5:2 E5:4 F#5:8 | E5:2 F#5:2 A5:4 C#6:4 B5:4 | G#5:8 E5:8 | " +
                "F#5:2 A5:2 C#6:4 B5:2 A5:2 G#5:4 | A5:2 B5:2 C#6:4 D6:4 C#6:4 | B5:4 A5:4 G#5:4 E5:4 | G#5:12 -:4 | " +
                "A5:8 F#5:8 | B5:8 G#5:8 | C#6:6 B5:2 A5:8 | F#5:12 -:4 | A5:4 B5:4 D6:8 | E6:4 D6:4 B5:8 | C#6:8 E#5:8 | G#5:12 -:4 | " +
                "F#5:2 A5:2 C#6:4 B5:2 A5:2 G#5:4 | A5:2 F#5:2 E5:4 F#5:8 | E5:2 F#5:2 A5:4 C#6:4 B5:4 | G#5:8 E5:8 | " +
                "D6:4 C#6:4 B5:4 A5:4 | F#5:4 A5:4 D6:8 | C#6:4 B5:4 G#5:8 | E#5:8 G#5:4 C#6:4", 0, 2, .82f),
                .36f, peak, delay: .3f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16), .2f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }

        /// <summary>
        /// OVERCLOCK: C minor, 136 BPM, 24 bars (~42.4 s). Darker and mechanical: a rolling 16th bass, a pulse lead
        /// jumping octaves, a half-time breakdown (bars 9-16) where the kick drops to beats 1 and 3.
        /// </summary>
        public static MusicTrack CreateOverclock()
        {
            var track = new MusicTrack(Overclock) { Bpm = 136f, Bars = 24, DelayBeats = .5f, DelayFeedback = .3f, DelayMix = .4f, DelayTone = 3000f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Cm", "Cm", "Ab", "Bb", "Cm", "Cm", "Fm", "G"),
                ChordLoop(8, "Ab", "Bb", "Gm", "Cm", "Ab", "Bb", "G", "G"),
                ChordLoop(8, "Cm", "Eb", "Ab", "Bb", "Fm", "Ab", "Gsus4", "G"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("C", MusicHarmony.HarmonicMinor, chords);
            var main = Enumerable.Range(0, 8).Concat(Enumerable.Range(16, 8)).ToList();
            var half = Enumerable.Range(8, 8).ToList();

            track.AddLayer(Drum("kick", DrumSound.Kick, InBars("X...X...X...X.x.", main).Concat(InBars("X.......X.......", half)), .38f, core));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", bars), .2f, core, pan: .2f));
            track.AddLayer(Synth("bass", PluckBass(300f, 1300f, .4f), Bass(chords, Bar, "RRrRRRrRRRrRORrR", 1), .5f, core, pump: .35f));
            track.AddLayer(Synth("pad", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 4, DetuneCents = 16f, StereoSpread = .9f,
                    Attack = .35f, Decay = .5f, Sustain = .85f, Release = .9f, Cutoff = 1300f, Resonance = .15f
                }, Pad(chords, Bar, 3, .7f), .2f, core, delay: .05f, pump: .5f));

            track.AddLayer(Drum("snare", DrumSound.Snare, InBars("....X.......X...", main).Concat(InBars("........X.......", half)), 1f, drive));
            track.AddLayer(Drum("rim", DrumSound.Rim, EveryBar("..o..o....o..o..", bars), .3f, drive, pan: -.25f));
            track.AddLayer(Synth("seq", ArpPluck(.15f, 1200f), Arp(chords, Bar, 1, new[] { 0, 0, 2, 0, 1, 0, 3, 2 }, 3, 1, .65f), .16f, drive, pan: .3f, delay: .25f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = "oxoxoxoxoxoxoxox", ArpOrder = new[] { 0, 1, 2, 1, 3, 2, 4, 2 }, ArpRate = 2, ArpOctave = 5, ArpPulseWidth = .2f, ArpCutoff = 1700f,
                Pulse = "R.rRo.rR5.rRo.rR", StabSteps = new[] { 0, 6, 10 }, DroneLow = "C2", DroneHigh = "G2", ShimmerOctave = 5,
                Toms = new[] { (12, 48), (14, 43) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Pulse, 2400f), Melody(
                "C5:2 C6:2 G5:2 Eb5:2 F5:4 G5:4 | Eb5:4 D5:4 C5:8 | Ab4:2 Ab5:2 Eb5:2 C5:2 Bb4:4 D5:4 | G4:8 B4:8 | " +
                "C5:2 C6:2 G5:2 Eb5:2 F5:4 G5:4 | Ab5:4 G5:4 Eb5:8 | F5:4 Ab5:4 C6:4 Ab5:4 | B5:8 G5:8 | " +
                "Eb5:12 C5:4 | F5:12 D5:4 | Bb4:8 D5:8 | C5:16 | Eb5:8 G5:8 | F5:8 D5:8 | B4:8 D5:8 | G5:12 -:4 | " +
                "C5:2 C6:2 G5:2 Eb5:2 F5:4 G5:4 | Bb5:4 G5:4 Eb5:8 | C6:4 Ab5:4 Eb5:8 | D5:4 F5:4 Bb5:8 | " +
                "C6:4 Bb5:4 Ab5:4 F5:4 | Eb5:4 F5:4 Ab5:8 | G5:4 F5:4 D5:8 | B4:8 D5:4 G5:4", 0, 2, .82f),
                .3f, peak, delay: .25f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 16), .2f, peak, pan: .2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }

        /// <summary>
        /// REDLINE: G minor, 144 BPM, 32 bars (~53.3 s). The fastest track: broken-beat snare, a driving 8th bass with
        /// fifths, a saw lead in long climbing lines, and a final 8 bars that modulate up a whole tone feel (Bb -> C -> D).
        /// </summary>
        public static MusicTrack CreateRedline()
        {
            var track = new MusicTrack(Redline) { Bpm = 144f, Bars = 32, DelayBeats = .75f, DelayFeedback = .32f, DelayMix = .42f, DelayTone = 3800f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Gm", "Eb", "Bb", "F", "Gm", "Eb", "Cm", "D"),
                ChordLoop(8, "Gm", "Eb", "Bb", "F", "Eb", "F", "D", "D"),
                ChordLoop(8, "Cm", "Gm", "Eb", "Bb", "Cm", "Eb", "F", "F"),
                ChordLoop(8, "Eb", "F", "Gm", "Gm", "Eb", "F", "Dsus4", "D"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("G", MusicHarmony.NaturalMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X.....X...X.....", bars), .4f, core));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", bars), .22f, core, pan: -.2f));
            track.AddLayer(Synth("bass", PluckBass(380f, 1600f, .3f), Bass(chords, Bar, "R.R.5.R.O.R.5.R.", 1), .5f, core, pump: .3f));
            track.AddLayer(Synth("pad", WarmPad(2000f, .25f), Pad(chords, Bar, 3, .7f), .22f, core, delay: .05f, pump: .55f));

            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X..o.o..X...", bars), .95f, drive));
            track.AddLayer(Drum("ride", DrumSound.OpenHat, EveryBar("..x...x...x...x.", bars), .16f, drive, pan: .3f));
            track.AddLayer(Synth("stab", ArpPluck(.45f, 2000f), Comp(chords, Bar, "..x..x....x..x..", 4, 1, .55f), .12f, drive, delay: .3f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = ".x.o.x.o.x.o.xox", ArpOrder = new[] { 0, 1, 2, 3, 4, 5, 4, 3, 2, 1 }, ArpOctave = 4, ArpPulseWidth = .3f, ArpCutoff = 1800f,
                Pulse = "RoRoRoRo5o5oRoOo", StabSteps = new[] { 2, 8, 14 }, DroneLow = "G1", DroneHigh = "D2", ShimmerOctave = 5,
                Toms = new[] { (11, 53), (15, 46) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 3000f), Melody(
                "G5:6 F5:2 D5:4 Bb4:4 | Eb5:6 D5:2 C5:8 | D5:4 F5:4 Bb5:4 A5:4 | F5:8 C5:8 | " +
                "G5:6 F5:2 D5:4 Bb4:4 | Eb5:6 F5:2 G5:8 | Eb5:4 G5:4 C6:4 Bb5:4 | A5:8 F#5:8 | " +
                "G5:4 A5:4 Bb5:8 | G5:4 Bb5:4 Eb6:8 | D6:4 C6:4 Bb5:8 | A5:8 F5:8 | G5:4 Eb5:4 Bb4:8 | C5:4 F5:4 A5:8 | F#5:8 A5:8 | D6:12 -:4 | " +
                "C6:8 Bb5:8 | D6:8 G5:8 | Bb5:6 C6:2 Bb5:8 | F5:12 -:4 | C6:4 D6:4 Eb6:8 | G5:4 Bb5:4 Eb6:8 | F6:8 Eb6:4 D6:4 | C6:16 | " +
                "Bb5:8 Eb6:8 | C6:8 F6:8 | D6:6 C6:2 Bb5:4 G5:4 | G5:16 | Bb5:8 G5:8 | C6:8 A5:8 | A5:8 G5:4 A5:4 | F#5:16", 0, 2, .82f),
                .34f, peak, delay: .28f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16, 24), .2f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23, 31), .42f, peak));
            return track;
        }
    }
}
