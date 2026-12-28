using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr2 Arcade SECTORS: one track per sector (ArenaSectors.Track). Sector 1 keeps the wave-band rotation (GRID RUN,
    /// NEON DRIVE), PILLARS plays OVERCLOCK, LANES REDLINE; BLACKOUT, BOMBARD and CROSSFIRE get the three tracks below.
    /// They render lazily like the round-1 ones (VectorAudioSetup), with the 7 reactive layers.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string LowLight = "lowlight", Fallout = "fallout", Pressure = "pressure";

        private static IReadOnlyList<MusicTrack> _sectors;
        /// <summary>The sector tracks (lazy renders; not part of <see cref="Everything"/>, which round 1 pins).</summary>
        public static IReadOnlyList<MusicTrack> Sectors => _sectors ??= new[] { CreateLowLight(), CreateFallout(), CreatePressure() };

        /// <summary>The Arcade track for a wave: the sector's own track, or the wave-band rotation where the sector has none.</summary>
        public static string SectorTrackFor(int wave) => ArenaSectors.ForWave(wave).Track ?? ArcadeTrackFor(wave);

        /// <summary>LOW LIGHT (BLACKOUT): D minor, 120 BPM, 24 bars. Sparse and close: a slow pulse kick, a muted bass, a
        /// glassy lead with room around it.</summary>
        public static MusicTrack CreateLowLight()
        {
            var track = new MusicTrack(LowLight) { Bpm = 120f, Bars = 24, DelayBeats = .75f, DelayFeedback = .45f, DelayMix = .5f, DelayTone = 2600f, TargetPeak = .86f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Dm", "Dm", "Bb", "A", "Dm", "F", "C", "A"),
                ChordLoop(8, "F", "C", "Gm", "Dm", "F", "Gm", "A", "A"),
                ChordLoop(8, "Dm", "Dm", "Bb", "A", "Gm", "Bb", "Asus4", "A"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("D", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X..x....X.......", bars), .4f, core));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("..x...x...x...x.", bars), .16f, core, pan: .25f));
            track.AddLayer(Synth("bass", PluckBass(260f, 900f, .3f), Bass(chords, Bar, "R.......R...O...", 1), .5f, core, pump: .3f));
            track.AddLayer(Synth("pad", WarmPad(1600f, .2f), Pad(chords, Bar, 3, .7f), .24f, core, delay: .1f, pump: .4f));

            track.AddLayer(Drum("rim", DrumSound.Rim, EveryBar("....o.......o..o", bars), .35f, drive, pan: -.2f));
            track.AddLayer(Synth("seq", ArpPluck(.3f, 1400f), Arp(chords, Bar, 2, new[] { 0, 2, 1, 2 }, 4, 1, .5f), .13f, drive, pan: .3f, delay: .4f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = ".o...o...o...o.o", ArpOrder = new[] { 0, 2, 4, 2 }, ArpOctave = 4, ArpPulseWidth = .35f, ArpCutoff = 1500f,
                Pulse = "R...R.r.O...R.r.", StabSteps = new[] { 4, 12 }, DroneLow = "D2", DroneHigh = "A2", ShimmerOctave = 5,
                Toms = new[] { (10, 50), (14, 45) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Triangle, 2600f), Melody(
                "D5:8 F5:4 E5:4 | D5:4 A4:4 -:8 | Bb4:8 D5:4 C5:4 | A4:12 -:4 | D5:8 F5:4 G5:4 | A5:4 G5:4 F5:8 | E5:8 G5:4 F5:4 | E5:12 -:4 | " +
                "F5:8 A5:8 | G5:4 F5:4 D5:8 | Bb4:8 D5:8 | C5:12 -:4 | A5:8 C6:8 | Bb5:4 A5:4 G5:8 | F5:8 E5:8 | C#5:12 -:4 | " +
                "D5:8 F5:4 E5:4 | D5:4 A4:4 -:8 | Bb4:8 D5:4 C5:4 | A4:12 -:4 | Bb4:4 D5:4 G5:8 | F5:4 E5:4 D5:8 | E5:8 C#5:8 | D5:16", 0, 2, .8f),
                .32f, peak, delay: .35f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 16), .16f, peak, pan: .2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .38f, peak));
            return track;
        }

        /// <summary>FALLOUT (BOMBARD): E minor, 140 BPM, 24 bars. Heavy: a pounding four-on-the-floor, a distorted 8th bass,
        /// a square lead that answers in octaves.</summary>
        public static MusicTrack CreateFallout()
        {
            var track = new MusicTrack(Fallout) { Bpm = 140f, Bars = 24, DelayBeats = .5f, DelayFeedback = .3f, DelayMix = .38f, DelayTone = 3200f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Em", "Em", "C", "D", "Em", "Em", "Am", "B"),
                ChordLoop(8, "C", "D", "Bm", "Em", "C", "D", "B", "B"),
                ChordLoop(8, "Em", "G", "C", "D", "Am", "C", "Bsus4", "B"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("E", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X...", bars), .42f, core));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", bars), .2f, core, pan: -.2f));
            track.AddLayer(Synth("bass", PluckBass(340f, 1500f, .35f), Bass(chords, Bar, "R.R.R.R.R.R.5.O.", 1), .5f, core, pump: .35f));
            track.AddLayer(Synth("pad", WarmPad(1900f, .2f), Pad(chords, Bar, 3, .7f), .2f, core, delay: .05f, pump: .55f));

            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X..x", bars), .95f, drive));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x...", bars), .22f, drive));
            track.AddLayer(Synth("stab", ArpPluck(.4f, 2100f), Comp(chords, Bar, "x..x..x...x..x..", 4, 1, .55f), .12f, drive, delay: .25f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = "x.oxx.oxx.oxx.ox", ArpOrder = new[] { 0, 1, 2, 3, 2, 1 }, ArpOctave = 5, ArpPulseWidth = .3f, ArpCutoff = 1900f,
                Pulse = "RrRrOrRrRr5rOrRr", StabSteps = new[] { 3, 9, 13 }, DroneLow = "E1", DroneHigh = "B1", ShimmerOctave = 5,
                Toms = new[] { (12, 52), (14, 47) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Square, 2700f), Melody(
                "E5:4 G5:4 B5:4 A5:4 | G5:4 F#5:4 E5:8 | C5:4 E5:4 G5:4 F#5:4 | D5:8 F#5:8 | E5:4 G5:4 B5:4 A5:4 | B5:4 C6:4 B5:8 | A5:4 C6:4 E6:4 C6:4 | D#6:8 B5:8 | " +
                "G5:12 E5:4 | A5:12 F#5:4 | D5:8 F#5:8 | E5:16 | G5:8 B5:8 | A5:8 F#5:8 | D#5:8 F#5:8 | B5:12 -:4 | " +
                "E5:4 G5:4 B5:4 A5:4 | G5:4 F#5:4 E5:8 | C6:4 B5:4 G5:8 | A5:4 F#5:4 D5:8 | C6:4 B5:4 A5:4 F#5:4 | G5:4 A5:4 C6:8 | B5:4 A5:4 F#5:8 | D#5:8 F#5:4 B5:4", 0, 2, .82f),
                .32f, peak, delay: .25f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16), .2f, peak, pan: .2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }

        /// <summary>PRESSURE (CROSSFIRE): B-flat minor, 148 BPM, 24 bars. The fastest sector: rolling 16th bass, a pulse
        /// lead jumping octaves, a half-time middle where the beams sweep.</summary>
        public static MusicTrack CreatePressure()
        {
            var track = new MusicTrack(Pressure) { Bpm = 148f, Bars = 24, DelayBeats = .75f, DelayFeedback = .32f, DelayMix = .42f, DelayTone = 3600f, TargetPeak = .89f };
            var (core, drive, peak) = ThreeStems(track);
            var chords = Concat(
                ChordLoop(8, "Bbm", "Gb", "Db", "Ab", "Bbm", "Gb", "Ebm", "F"),
                ChordLoop(8, "Gb", "Ab", "Fm", "Bbm", "Gb", "Ab", "F", "F"),
                ChordLoop(8, "Bbm", "Db", "Gb", "Ab", "Ebm", "Gb", "Fsus4", "F"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("Bb", MusicHarmony.HarmonicMinor, chords);
            var main = Enumerable.Range(0, 8).Concat(Enumerable.Range(16, 8)).ToList();
            var half = Enumerable.Range(8, 8).ToList();

            track.AddLayer(Drum("kick", DrumSound.Kick, InBars("X...X...X...X.x.", main).Concat(InBars("X.......X.......", half)), .4f, core));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("xxx.xxx.xxx.xxx.", bars), .18f, core, pan: .2f));
            track.AddLayer(Synth("bass", PluckBass(320f, 1400f, .4f), Bass(chords, Bar, "RRrRRRrRORrRRRrR", 1), .5f, core, pump: .35f));
            track.AddLayer(Synth("pad", WarmPad(2100f, .2f), Pad(chords, Bar, 3, .7f), .2f, core, delay: .05f, pump: .5f));

            track.AddLayer(Drum("snare", DrumSound.Snare, InBars("....X.......X...", main).Concat(InBars("........X.......", half)), 1f, drive));
            track.AddLayer(Drum("rim", DrumSound.Rim, EveryBar("..o..o....o..o..", bars), .28f, drive, pan: -.25f));
            track.AddLayer(Synth("seq", ArpPluck(.15f, 1300f), Arp(chords, Bar, 1, new[] { 0, 0, 2, 0, 1, 0, 3, 2 }, 3, 1, .6f), .15f, drive, pan: .3f, delay: .25f));

            AddReactiveLayers(track, chords, new ReactiveVoicing
            {
                Hats = "oxoxoxoxoxoxoxox", ArpOrder = new[] { 0, 1, 2, 1, 3, 2, 4, 2 }, ArpRate = 2, ArpOctave = 5, ArpPulseWidth = .2f, ArpCutoff = 1800f,
                Pulse = "R.rRo.rR5.rRo.rR", StabSteps = new[] { 0, 6, 10 }, DroneLow = "Bb1", DroneHigh = "F2", ShimmerOctave = 5,
                Toms = new[] { (12, 49), (14, 44) },
            });

            track.AddLayer(Synth("lead", Lead(SynthWave.Pulse, 2500f), Melody(
                "Bb4:2 Bb5:2 F5:2 Db5:2 Eb5:4 F5:4 | Db5:4 C5:4 Bb4:8 | Gb4:2 Gb5:2 Db5:2 Bb4:2 Ab4:4 C5:4 | F4:8 A4:8 | " +
                "Bb4:2 Bb5:2 F5:2 Db5:2 Eb5:4 F5:4 | Gb5:4 F5:4 Db5:8 | Eb5:4 Gb5:4 Bb5:4 Gb5:4 | A5:8 F5:8 | " +
                "Db5:12 Bb4:4 | Eb5:12 C5:4 | Ab4:8 C5:8 | Bb4:16 | Db5:8 F5:8 | Eb5:8 C5:8 | A4:8 C5:8 | F5:12 -:4 | " +
                "Bb4:2 Bb5:2 F5:2 Db5:2 Eb5:4 F5:4 | Ab5:4 F5:4 Db5:8 | Bb5:4 Gb5:4 Db5:8 | C5:4 Eb5:4 Ab5:8 | Bb5:4 Ab5:4 Gb5:4 Eb5:4 | Db5:4 Eb5:4 Gb5:8 | F5:4 Eb5:4 C5:8 | A4:8 C5:4 F5:4", 0, 2, .82f),
                .3f, peak, delay: .25f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 16), .2f, peak, pan: -.2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23), .42f, peak));
            return track;
        }
    }
}
