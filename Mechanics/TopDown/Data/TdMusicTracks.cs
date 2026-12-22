using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// THORNVALE's procedural soundtrack, as data for the shared music mechanic: VALE (overworld and title, warm and
    /// walking), DUNGEON (low, sparse, minor), KEEPER (boss, driving), and ENDING (the vale theme slowed down).
    /// </summary>
    public static class TdMusicTracks
    {
        public const string Vale = "td-vale", Dungeon = "td-dungeon", Boss = "td-boss", Ending = "td-ending";
        private const int Bar = 16;

        private static IReadOnlyList<MusicTrack> _all;
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateVale(), CreateDungeon(), CreateBoss(), CreateEnding() };

        private static MusicLayer Synth(string name, SynthPatch patch, IEnumerable<MusicNote> notes, float gain, float pan = 0f, float delay = 0f)
        {
            var layer = new MusicLayer(name, 0) { Patch = patch, Gain = gain, Pan = pan, DelaySend = delay };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static MusicLayer Drum(string name, DrumSound sound, IEnumerable<MusicNote> notes, float gain, float pan = 0f)
        {
            var layer = new MusicLayer(name, 0) { Drum = sound, Gain = gain, Pan = pan };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static List<MusicNote> EveryBar(string pattern, int bars, int pitch = 60) => Repeat(Steps(pattern, pitch), Bar, bars);

        private static SynthPatch Pluck(float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Triangle, Voices = 2, DetuneCents = 6f, Attack = .004f, Decay = .3f, Sustain = .1f, Release = .25f, Cutoff = cutoff, CutoffEnv = 1200f, FilterDecay = .12f
        };

        private static SynthPatch SoftPad(float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 4, DetuneCents = 10f, StereoSpread = .7f, Attack = .6f, Decay = .5f, Sustain = .8f, Release = 1f, Cutoff = cutoff
        };

        private static SynthPatch Lead() => new SynthPatch
        {
            Wave = SynthWave.Pulse, PulseWidth = .35f, Voices = 1, Attack = .01f, Decay = .25f, Sustain = .6f, Release = .2f, Cutoff = 2600f,
            VibratoRate = 5.5f, VibratoCents = 9f, VibratoDelay = .25f
        };

        /// <summary>VALE: G major, 100 BPM, 8 bars. Pad, walking bass, pluck arpeggio, a light beat and a tune.</summary>
        public static MusicTrack CreateVale()
        {
            var t = new MusicTrack(Vale) { Bpm = 100f, Bars = 8, DelayBeats = .75f, DelayFeedback = .3f, DelayMix = .4f, TargetPeak = .8f };
            var chords = ChordLoop(8, "G", "Em", "C", "D", "G", "Bm", "C", "D");
            t.Layers.Add(Synth("pad", SoftPad(1400f), Pad(chords, Bar, 3, .6f), .2f, delay: .1f));
            t.Layers.Add(Synth("bass", new SynthPatch { Wave = SynthWave.Triangle, Attack = .01f, Decay = .2f, Sustain = .7f, Release = .1f, Cutoff = 700f },
                Bass(chords, Bar, "R---5---R---5---", 2), .34f));
            t.Layers.Add(Synth("arp", Pluck(2200f), Arp(chords, Bar, 2, new[] { 0, 1, 2, 1 }, 4, 2, .55f), .2f, pan: .25f, delay: .35f));
            t.Layers.Add(Drum("kick", DrumSound.Kick, EveryBar("x.......x.......", 8), .35f));
            t.Layers.Add(Drum("hat", DrumSound.ClosedHat, EveryBar("..x...x...x...x.", 8), .28f, pan: -.2f));
            t.Layers.Add(Synth("tune", Lead(),
                Melody("B4:4 D5:4 G5:6 F#5:2 | E5:8 D5:8 | C5:4 E5:4 G5:4 E5:4 | F#5:8 A5:8 | " +
                       "G5:6 F#5:2 D5:8 | B4:4 D5:4 F#5:8 | E5:4 C5:4 E5:4 G5:4 | F#5:12 -:4", 0, 2, .7f), .22f, pan: -.1f, delay: .3f));
            return t;
        }

        /// <summary>DUNGEON: D minor, 76 BPM, 8 bars. A low drone, a slow two-note bass and sparse high plucks.</summary>
        public static MusicTrack CreateDungeon()
        {
            var t = new MusicTrack(Dungeon) { Bpm = 76f, Bars = 8, DelayBeats = 1.5f, DelayFeedback = .45f, DelayMix = .55f, TargetPeak = .75f };
            var chords = ChordLoop(8, "Dm", "Dm", "Bb", "A", "Dm", "Dm", "Gm", "A");
            t.Layers.Add(Synth("drone", SoftPad(700f), Pad(chords, Bar, 2, .55f), .26f));
            t.Layers.Add(Synth("bass", new SynthPatch { Wave = SynthWave.Sine, Attack = .02f, Decay = .4f, Sustain = .6f, Release = .3f, Cutoff = 500f },
                Bass(chords, Bar, "R-------5-------", 1), .4f));
            t.Layers.Add(Synth("drip", Pluck(3000f), Arp(chords, Bar, 4, new[] { 2, 0, 1, 2 }, 5, 1, .45f), .14f, pan: .35f, delay: .6f));
            t.Layers.Add(Drum("tom", DrumSound.Tom, EveryBar("x...........x...", 8, 48), .25f));
            return t;
        }

        /// <summary>KEEPER (boss): E minor, 138 BPM, 8 bars. Driving bass, snare backbeat, a stabbing lead.</summary>
        public static MusicTrack CreateBoss()
        {
            var t = new MusicTrack(Boss) { Bpm = 138f, Bars = 8, DelayBeats = .5f, DelayFeedback = .25f, DelayMix = .3f, TargetPeak = .88f };
            var chords = ChordLoop(8, "Em", "Em", "C", "D", "Em", "Em", "C", "B");
            t.Layers.Add(Synth("bass", new SynthPatch { Wave = SynthWave.Saw, Voices = 2, DetuneCents = 7f, SubOctave = .5f, Attack = .003f, Decay = .12f, Sustain = .4f, Release = .05f, Cutoff = 900f, CutoffEnv = 1400f, FilterDecay = .08f, Resonance = .3f },
                Bass(chords, Bar, "R.R.R.R.R.R.5.R.", 2), .4f));
            t.Layers.Add(Synth("pad", SoftPad(1800f), Pad(chords, Bar, 3, .5f), .16f));
            t.Layers.Add(Drum("kick", DrumSound.Kick, EveryBar("x...x...x...x...", 8), .45f));
            t.Layers.Add(Drum("snare", DrumSound.Snare, EveryBar("....x.......x...", 8), .4f));
            t.Layers.Add(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.x.", 8), .22f, pan: .2f));
            t.Layers.Add(Synth("lead", Lead(),
                Melody("E5:2 -:2 E5:2 G5:2 F#5:4 E5:4 | B4:8 D5:8 | C5:2 -:2 C5:2 E5:2 D5:4 C5:4 | D5:8 F#5:8 | " +
                       "E5:2 -:2 E5:2 G5:2 B5:4 A5:4 | G5:8 E5:8 | C5:4 E5:4 G5:4 E5:4 | D#5:12 -:4", 0, 2, .75f), .2f, delay: .2f));
            return t;
        }

        /// <summary>ENDING: the vale tune at half pace over the pad.</summary>
        public static MusicTrack CreateEnding()
        {
            var t = new MusicTrack(Ending) { Bpm = 70f, Bars = 8, DelayBeats = .75f, DelayFeedback = .4f, DelayMix = .5f, TargetPeak = .75f };
            var chords = ChordLoop(8, "G", "Em", "C", "D", "G", "Bm", "C", "G");
            t.Layers.Add(Synth("pad", SoftPad(1600f), Pad(chords, Bar, 3, .6f), .24f, delay: .2f));
            t.Layers.Add(Synth("arp", Pluck(2400f), Arp(chords, Bar, 4, new[] { 0, 1, 2, 1 }, 4, 2, .5f), .18f, pan: .2f, delay: .4f));
            t.Layers.Add(Synth("tune", Lead(),
                Melody("B4:4 D5:4 G5:6 F#5:2 | E5:8 D5:8 | C5:4 E5:4 G5:4 E5:4 | F#5:8 A5:8 | " +
                       "G5:6 F#5:2 D5:8 | B4:4 D5:4 F#5:8 | E5:4 C5:4 E5:4 F#5:4 | G5:16", 0, 2, .6f), .2f, delay: .4f));
            return t;
        }
    }
}
