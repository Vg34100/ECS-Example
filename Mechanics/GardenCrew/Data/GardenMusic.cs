using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// GARDEN CREW's procedural soundtrack (shared Mechanics/Audio/Music): TITLE (slow, warm), GARDEN (the day: plucked
    /// bass and marimba with a busier stem that rises during fights), DUSK (minor, ticking, for the last minute).
    /// </summary>
    public static class GardenMusic
    {
        public const string Title = "garden-title", Day = "garden-day", Dusk = "garden-dusk";
        private const int Bar = 16;

        private static IReadOnlyList<MusicTrack> _all;
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateTitle(), CreateDay(), CreateDusk() };

        public static IReadOnlyList<MusicShowcaseRender> Showcase() => new[]
        {
            MusicShowcaseRender.Loop("garden-title.wav", All[0], 0f),
            MusicShowcaseRender.Loop("garden-day-calm.wav", All[1], 0f),
            MusicShowcaseRender.Loop("garden-day-busy.wav", All[1], 1f),
            MusicShowcaseRender.Loop("garden-dusk.wav", All[2], 0f),
        };

        private static SynthPatch Marimba(float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Triangle, Attack = .002f, Decay = .22f, Sustain = 0f, Release = .15f, Cutoff = cutoff, Gain = 1f,
        };

        private static SynthPatch Flute() => new SynthPatch
        {
            Wave = SynthWave.Sine, Voices = 2, DetuneCents = 4f, StereoSpread = .25f, Attack = .05f, Decay = .3f, Sustain = .8f,
            Release = .35f, Cutoff = 4000f, VibratoRate = 5f, VibratoCents = 12f, VibratoDelay = .25f,
        };

        private static SynthPatch SoftPad(float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Triangle, Voices = 3, DetuneCents = 8f, StereoSpread = .7f, Attack = .6f, Decay = .5f, Sustain = .8f,
            Release = 1f, Cutoff = cutoff,
        };

        private static SynthPatch PluckBass() => new SynthPatch
        {
            Wave = SynthWave.Triangle, SubOctave = .4f, Attack = .003f, Decay = .18f, Sustain = .25f, Release = .08f, Cutoff = 900f,
        };

        private static MusicLayer Synth(string name, SynthPatch patch, IEnumerable<MusicNote> notes, float gain, int stem = 0, float pan = 0f, float delay = 0f)
        {
            var layer = new MusicLayer(name, stem) { Patch = patch, Gain = gain, Pan = pan, DelaySend = delay };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static MusicLayer Drum(string name, DrumSound sound, IEnumerable<MusicNote> notes, float gain, int stem = 0, float pan = 0f)
        {
            var layer = new MusicLayer(name, stem) { Drum = sound, Gain = gain, Pan = pan };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static List<MusicNote> EveryBar(string pattern, int bars, int pitch = 60) => Repeat(Steps(pattern, pitch), Bar, bars);

        /// <summary>TITLE: F major, 80 BPM, 8 bars. Pad, marimba arpeggio, a flute line.</summary>
        public static MusicTrack CreateTitle()
        {
            var track = new MusicTrack(Title) { Bpm = 80f, Bars = 8, DelayBeats = .75f, DelayFeedback = .35f, DelayMix = .4f, DelayTone = 2800f, TargetPeak = .8f };
            var chords = ChordLoop(8, "Fmaj7", "Fmaj7", "Bbmaj7", "Bbmaj7", "Dm7", "Dm7", "C", "Csus4");
            track.AddLayer(Synth("pad", SoftPad(1400f), Pad(chords, Bar, 3, .6f), .3f));
            track.AddLayer(Synth("marimba", Marimba(2600f), Arp(chords, Bar, 2, new[] { 0, 2, 1, 3, 2, 1, 3, 2 }, 4, 2, .7f), .3f, pan: .2f, delay: .35f));
            track.AddLayer(Synth("flute", Flute(), Melody("C5:6 A4:2 F4:8 | D5:6 C5:2 Bb4:8 | A4:4 C5:4 F5:8 | E5:8 G4:8", 0, 2, .7f), .32f, pan: -.15f, delay: .3f));
            return track;
        }

        /// <summary>
        /// DAY: C major, 104 BPM, 8 bars. Stem 0 (always): pluck bass, marimba, soft kick and rim. Stem 1 (intensity .35+,
        /// fights and carrying): shaker, counter melody, clap.
        /// </summary>
        public static MusicTrack CreateDay()
        {
            var track = new MusicTrack(Day) { Bpm = 104f, Bars = 8, Swing = .12f, DelayBeats = .5f, DelayFeedback = .25f, DelayMix = .3f, DelayTone = 3200f, TargetPeak = .85f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("base"));
            track.Stems.Add(new MusicStem("busy", .3f, .7f));
            var chords = ChordLoop(8, "C", "Am7", "F", "G", "C", "Em7", "F", "G7");
            track.AddLayer(Synth("bass", PluckBass(), Bass(chords, Bar, "R---R-5-R---5-R-", 2), .38f));
            track.AddLayer(Synth("marimba", Marimba(3000f), Arp(chords, Bar, 2, new[] { 0, 1, 2, 1, 3, 2, 1, 2 }, 4, 2, .68f), .26f, pan: .25f, delay: .2f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X.......x.......", 8), .32f));
            track.AddLayer(Drum("rim", DrumSound.ClosedHat, EveryBar("....x.......x...", 8), .35f, pan: -.2f));
            track.AddLayer(Synth("melody", Flute(), Melody("E5:4 G5:4 E5:4 C5:4 | A4:8 C5:8 | F5:4 E5:4 D5:4 C5:4 | D5:16 | " +
                                                           "E5:4 G5:4 C6:4 B5:4 | G5:8 E5:8 | F5:4 A5:4 G5:4 F5:4 | D5:12 -:4", 0, 2, .6f), .22f, pan: -.1f, delay: .3f));
            track.AddLayer(Drum("shaker", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", 8), .22f, stem: 1, pan: .3f));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....o.......o...", 8), .45f, stem: 1));
            track.AddLayer(Synth("counter", Marimba(2200f), Melody("C4:2 E4:2 G4:2 E4:2 C4:2 E4:2 G4:2 A4:2 | A3:2 C4:2 E4:2 C4:2 A3:2 C4:2 E4:2 G4:2 | " +
                                                                  "F3:2 A3:2 C4:2 A3:2 F3:2 A3:2 C4:2 D4:2 | G3:2 B3:2 D4:2 B3:2 G3:2 B3:2 D4:2 F4:2", 0, 2, .6f), .22f, stem: 1, pan: -.3f));
            return track;
        }

        /// <summary>DUSK: A minor, 96 BPM, 8 bars. Low pad, ticking rim, a falling marimba line.</summary>
        public static MusicTrack CreateDusk()
        {
            var track = new MusicTrack(Dusk) { Bpm = 96f, Bars = 8, DelayBeats = .75f, DelayFeedback = .4f, DelayMix = .45f, DelayTone = 2200f, TargetPeak = .82f };
            var chords = ChordLoop(8, "Am", "Am", "F", "F", "Dm", "Dm", "E", "E7");
            track.AddLayer(Synth("pad", SoftPad(900f), Pad(chords, Bar, 3, .6f), .34f));
            track.AddLayer(Synth("bass", PluckBass(), Bass(chords, Bar, "R-------R-------", 2), .34f));
            track.AddLayer(Drum("tick", DrumSound.ClosedHat, EveryBar("x...x...x...x...", 8), .35f, pan: .2f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...............", 8), .3f));
            track.AddLayer(Synth("fall", Marimba(2000f), Melody("E5:4 D5:4 C5:4 B4:4 | A4:16 | F5:4 E5:4 D5:4 C5:4 | A4:16 | " +
                                                              "D5:4 C5:4 B4:4 A4:4 | F4:16 | B4:4 C5:4 D5:4 E5:4 | G#4:16", 0, 2, .6f), .28f, pan: -.2f, delay: .4f));
            return track;
        }
    }
}
