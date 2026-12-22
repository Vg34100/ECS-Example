using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// Highpine's procedural soundtrack as data for the shared music player: TRAIL (outdoors, warm, light beat that
    /// grows with intensity), CAVE (sparse and low), SUMMIT (ending, bright).
    /// </summary>
    public static class HikeMusic
    {
        public const string Trail = "hike-trail", Cave = "hike-cave", Summit = "hike-summit";
        private const int Bar = 16;

        private static IReadOnlyList<MusicTrack> _all;
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateTrail(), CreateCave(), CreateSummit() };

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

        private static SynthPatch SoftPad(float cutoff) => new SynthPatch
        { Wave = SynthWave.Triangle, Voices = 3, DetuneCents = 8f, StereoSpread = .7f, Attack = .6f, Decay = .4f, Sustain = .8f, Release = 1f, Cutoff = cutoff };

        private static SynthPatch Pluck(float cutoff) => new SynthPatch
        { Wave = SynthWave.Pulse, PulseWidth = .35f, Attack = .004f, Decay = .3f, Sustain = 0f, Release = .25f, Cutoff = cutoff, CutoffEnv = 1400f, FilterDecay = .12f };

        private static SynthPatch Flute => new SynthPatch
        { Wave = SynthWave.Sine, Voices = 2, DetuneCents = 4f, Attack = .05f, Decay = .3f, Sustain = .75f, Release = .4f, Cutoff = 3600f, VibratoRate = 5f, VibratoCents = 12f, VibratoDelay = .25f };

        private static SynthPatch Bass => new SynthPatch
        { Wave = SynthWave.Triangle, Attack = .01f, Decay = .25f, Sustain = .7f, Release = .2f, Cutoff = 700f };

        /// <summary>TRAIL: F major, 96 BPM, 16 bars. Core pad/bass/arp; "walk" stem (soft beat + melody) from intensity .3.</summary>
        public static MusicTrack CreateTrail()
        {
            var track = new MusicTrack(Trail) { Bpm = 96f, Bars = 16, DelayBeats = .75f, DelayFeedback = .35f, DelayMix = .4f, DelayTone = 3000f, TargetPeak = .8f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("walk", .3f, .55f));
            var chords = Concat(ChordLoop(8, "F", "F", "Dm", "Dm", "Bb", "Bb", "C", "C"), ChordLoop(8, "Bb", "C", "Am", "Dm", "Bb", "C", "F", "F"));
            track.AddLayer(Synth("pad", SoftPad(1500f), Pad(chords, Bar, 3, .6f), .24f, delay: .1f));
            track.AddLayer(Synth("bass", Bass, Bass(chords, Bar, "R.....R.R.....5.", 2), .32f));
            track.AddLayer(Synth("arp", Pluck(2200f), Arp(chords, Bar, 2, new[] { 0, 1, 2, 1, 3, 2, 1, 2 }, 4, 2, .55f), .2f, pan: .2f, delay: .45f));
            track.AddLayer(Drum("kick", DrumSound.Kick, Repeat(Steps("X.......x.......", 60), Bar, 16), .3f, 1));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, Repeat(Steps("..x...x...x...x.", 60), Bar, 16), .3f, 1, -.2f));
            track.AddLayer(Synth("melody", Flute,
                Melody("A5:4 C6:4 A5:4 G5:4 | F5:8 D5:8 | D5:4 F5:4 G5:4 A5:4 | G5:12 -:4 | " +
                       "F5:4 G5:4 A5:8 | G5:4 E5:4 C5:8 | D5:4 E5:4 F5:4 A5:4 | F5:12 -:4", 8 * Bar, 2, .7f), .32f, 1, -.1f, .35f));
            return track;
        }

        /// <summary>CAVE: A minor, 72 BPM, 8 bars, low pad and slow drips.</summary>
        public static MusicTrack CreateCave()
        {
            var track = new MusicTrack(Cave) { Bpm = 72f, Bars = 8, DelayBeats = 1f, DelayFeedback = .5f, DelayMix = .55f, DelayTone = 1800f, TargetPeak = .7f };
            var chords = ChordLoop(8, "Am", "Am", "Fmaj7", "Fmaj7", "Dm", "Dm", "E", "E");
            track.AddLayer(Synth("pad", SoftPad(800f), Pad(chords, Bar, 3, .55f), .3f, delay: .2f));
            track.AddLayer(Synth("bass", Bass, Bass(chords, Bar, "R...............", 2), .3f));
            track.AddLayer(Synth("drip", Pluck(3000f), Arp(chords, Bar, 8, new[] { 4, 2, 5, 3 }, 5, 1, .4f), .14f, pan: .35f, delay: .7f));
            return track;
        }

        /// <summary>SUMMIT: F major, 104 BPM, 8 bars, everything up.</summary>
        public static MusicTrack CreateSummit()
        {
            var track = new MusicTrack(Summit) { Bpm = 104f, Bars = 8, DelayBeats = .75f, DelayFeedback = .3f, DelayMix = .35f, DelayTone = 3400f, TargetPeak = .85f };
            var chords = ChordLoop(8, "F", "C", "Dm", "Bb", "F", "C", "Bb", "C");
            track.AddLayer(Synth("pad", SoftPad(2200f), Pad(chords, Bar, 3, .65f), .26f, delay: .1f));
            track.AddLayer(Synth("bass", Bass, Bass(chords, Bar, "R...R...R...R.5.", 2), .32f));
            track.AddLayer(Synth("arp", Pluck(2800f), Arp(chords, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 2, 3 }, 4, 2, .6f), .2f, pan: .2f, delay: .4f));
            track.AddLayer(Drum("kick", DrumSound.Kick, Repeat(Steps("X...x...X...x...", 60), Bar, 8), .32f));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, Repeat(Steps("..x...x...x...x.", 60), Bar, 8), .3f, 0, -.2f));
            track.AddLayer(Synth("melody", Flute, Melody("C6:4 A5:4 G5:4 F5:4 | E5:8 G5:8 | A5:4 F5:4 D5:4 F5:4 | G5:16 | " +
                "C6:4 A5:4 G5:4 F5:4 | E5:8 G5:8 | F5:4 D5:4 E5:4 G5:4 | F5:16", 0, 2, .75f), .34f, 0, -.1f, .3f));
            return track;
        }
    }
}
