using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 boss themes (2026-12-27), shared by boss family like Star Fox 64's Boss A/B/C: OVERSEER (the original
    /// BOSS track) for the eye and the king, HIVE for the worm and the insect, MIND for the brain (False Mind, ECHO),
    /// CHORUS for the final boss. Stems fade in as the boss loses health.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string BossHive = "boss-hive", BossMind = "boss-mind", BossChorus = "boss-chorus";

        /// <summary>
        /// HIVE (worm, insect): D minor with a flat second, 150 BPM, 24 bars (38.4 s). Skittering: a stuttering 16th bass,
        /// tom grooves instead of a backbeat, a chromatic crawling lead in the rage stem.
        /// </summary>
        public static MusicTrack CreateBossHive()
        {
            var track = new MusicTrack(BossHive) { Bpm = 150f, Bars = 24, DelayBeats = .5f, DelayFeedback = .28f, DelayMix = .35f, DelayTone = 2800f, TargetPeak = .89f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("rage", .3f, .6f));
            const int core = 0, rage = 1;
            var chords = Concat(
                ChordLoop(8, "Dm", "Dm", "Eb", "Dm", "Dm", "Bb", "C", "A"),
                ChordLoop(8, "Gm", "Gm", "Dm", "Dm", "Bb", "C", "A", "A"),
                ChordLoop(8, "Dm", "Eb", "Dm", "Eb", "Bb", "Gm", "A", "A"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("D", MusicHarmony.Phrygian, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X..X..X...X..X..", bars), .38f, core));
            track.AddLayer(Drum("toms", DrumSound.Tom, Enumerable.Range(0, bars).SelectMany(b => new[]
                { new MusicNote(b * Bar + 4, 1, 50, .7f), new MusicNote(b * Bar + 7, 1, 47, .6f), new MusicNote(b * Bar + 12, 1, 43, .8f), new MusicNote(b * Bar + 14, 1, 47, .5f) }),
                .4f, core, pan: -.15f));
            track.AddLayer(Drum("hats", DrumSound.ClosedHat, EveryBar("xoxoxoxoxoxoxoxo", bars), .18f, core, pan: .25f));
            track.AddLayer(Synth("bass", PluckBass(380f, 1500f, .6f), Bass(chords, Bar, "RRR.RR.RRR.R.ORR", 1), .46f, core));
            track.AddLayer(Synth("pad", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 4, DetuneCents = 22f, StereoSpread = .9f,
                    Attack = .6f, Decay = .5f, Sustain = .85f, Release = 1f, Cutoff = 700f, Resonance = .25f
                }, Pad(chords, Bar, 3, .7f), .2f, core, delay: .05f));

            track.AddLayer(Synth("lead", Lead(SynthWave.Square, 2000f), Melody(
                "D5:2 Eb5:2 D5:2 C#5:2 D5:8 | F5:2 E5:2 Eb5:2 D5:2 A4:8 | Bb4:4 A4:4 G4:4 Eb5:4 | D5:12 -:4 | " +
                "D5:2 Eb5:2 F5:2 Eb5:2 D5:4 A5:4 | G5:4 F5:4 Eb5:8 | E5:4 F5:4 G5:4 A5:4 | C#5:12 -:4 | " +
                "G5:4 Bb5:4 A5:8 | G5:4 F5:4 D5:8 | A5:2 Bb5:2 A5:2 G5:2 F5:8 | D5:16 | F5:4 D5:4 Bb4:8 | E5:4 G5:4 C6:8 | C#6:8 A5:8 | E5:16 | " +
                "D6:2 Eb6:2 D6:2 C#6:2 D6:8 | Eb6:4 D6:4 Bb5:8 | A5:2 Bb5:2 A5:2 G#5:2 A5:8 | Eb6:4 D6:4 A5:8 | F5:4 D5:4 Bb4:8 | G4:4 Bb4:4 D5:8 | C#5:8 E5:8 | A5:16", 0, 2, .82f),
                .26f, rage, delay: .22f));
            track.AddLayer(Synth("skitter", ArpPluck(.2f, 2200f), Arp(chords, Bar, 1, new[] { 0, 2, 1, 3, 0, 2, 4, 1 }, 4, 1, .6f), .12f, rage, pan: .35f, delay: .2f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X..x", bars), .8f, rage));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16), .2f, rage, pan: .2f));
            return track;
        }

        /// <summary>
        /// MIND (False Mind, ECHO): F minor, 124 BPM, 16 bars (~31 s). Unsettling: a 3-against-4 pulse, tritone pad
        /// colors, glassy FM bells that answer a low saw lead, a heavy half-time backbeat in the rage stem.
        /// </summary>
        public static MusicTrack CreateBossMind()
        {
            var track = new MusicTrack(BossMind) { Bpm = 124f, Bars = 16, DelayBeats = .75f, DelayFeedback = .45f, DelayMix = .5f, DelayTone = 2600f, TargetPeak = .89f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("rage", .3f, .6f));
            const int core = 0, rage = 1;
            var chords = Concat(
                ChordLoop(8, "Fm", "Fm", "Db", "Bdim", "Fm", "Fm", "Gb", "C"),
                ChordLoop(8, "Bbm", "Db", "Fm", "Fm", "Gb", "Db", "C", "C"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("F", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X.....X.....X...", bars), .4f, core));
            track.AddLayer(Drum("rim", DrumSound.Rim, EveryBar("..x..x..x..x..x.", bars), .3f, core, pan: .3f));
            track.AddLayer(Synth("bass", PluckBass(300f, 1100f, .5f), Bass(chords, Bar, "R..R..R..R..R.O.", 1), .48f, core));
            track.AddLayer(Synth("pad", new SynthPatch
                {
                    Wave = SynthWave.Square, Voices = 3, DetuneCents = 14f, StereoSpread = .9f,
                    Attack = .7f, Decay = .5f, Sustain = .85f, Release = 1.2f, Cutoff = 800f, Resonance = .3f, VibratoRate = .3f, VibratoCents = 15f
                }, Pad(chords, Bar, 3, .7f), .18f, core, delay: .1f));
            track.AddLayer(Synth("glass", new SynthPatch
                {
                    Model = SynthModel.Fm, FmRatio = 7.1f, FmIndex = 2f, FmIndexDecay = .1f, ExpDecay = true,
                    Attack = .001f, Decay = .9f, Sustain = 0f, Release = .5f, Cutoff = 8000f,
                }, Arp(chords, Bar, 3, new[] { 4, 2, 5, 1, 3, 0 }, 5, 1, .55f), .1f, core, pan: -.35f, delay: .55f));

            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 1700f), Melody(
                "F4:6 Ab4:2 C5:8 | B4:8 G4:8 | Db5:6 C5:2 Ab4:8 | B4:12 -:4 | F4:6 Ab4:2 C5:8 | Db5:4 C5:4 Bb4:8 | Gb4:8 Bb4:8 | E4:12 -:4 | " +
                "Bb4:6 Db5:2 F5:8 | Ab5:8 F5:8 | C5:6 Db5:2 Eb5:8 | F5:12 -:4 | Gb5:6 F5:2 Db5:8 | Ab5:4 Gb5:4 F5:8 | E5:8 G5:8 | C6:12 -:4", 0, 2, .82f),
                .26f, rage, delay: .3f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("........X.......", bars), 1f, rage));
            track.AddLayer(Drum("hats", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.xo", bars), .2f, rage, pan: -.2f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8), .2f, rage));
            return track;
        }

        /// <summary>
        /// CHORUS (final boss): C# minor like ACT III, 138 BPM, 32 bars (~55.7 s). Three stems that follow its phases by
        /// health: core (choir, bass, drums), SPLIT from 33% (the falling motif as a 16th arpeggio, snare), CHOIR from
        /// 66% (a soaring lead and a second, higher choir).
        /// </summary>
        public static MusicTrack CreateBossChorus()
        {
            var track = new MusicTrack(BossChorus) { Bpm = 138f, Bars = 32, DelayBeats = .75f, DelayFeedback = .4f, DelayMix = .45f, DelayTone = 3000f, TargetPeak = .89f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("ring"));
            track.Stems.Add(new MusicStem("split", .3f, .4f));
            track.Stems.Add(new MusicStem("choir", .62f, .72f));
            const int ring = 0, split = 1, choir = 2;
            var chords = Concat(
                ChordLoop(8, "C#m", "C#m", "A", "A", "F#m", "F#m", "G#", "G#"),
                ChordLoop(8, "C#m", "B", "A", "G#", "C#m", "B", "A", "G#"),
                ChordLoop(8, "A", "B", "C#m", "C#m", "F#m", "G#", "A", "G#"),
                ChordLoop(8, "C#m", "E", "A", "B", "F#m", "A", "G#sus4", "G#"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("C#", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X...X...X...X.x.", bars), .38f, ring));
            track.AddLayer(Drum("hats", DrumSound.ClosedHat, EveryBar("x.X.x.X.x.X.x.X.", bars), .2f, ring, pan: .25f));
            track.AddLayer(Synth("bass", PluckBass(400f, 1300f, .5f), Bass(chords, Bar, "R.RR R.RR R.RR O.5.", 1), .46f, ring));
            track.AddLayer(Synth("choir", ChoirPad(1600f), Pad(chords, Bar, 3, .75f), .28f, ring, delay: .08f));
            track.AddLayer(Synth("bell", new SynthPatch
                {
                    Model = SynthModel.Fm, FmRatio = 3.5f, FmIndex = 3f, FmIndexDecay = .5f, FmIndexSustain = .3f, ExpDecay = true,
                    Attack = .002f, Decay = 2f, Sustain = 0f, Release = 1f, Cutoff = 7000f,
                }, Enumerable.Range(0, bars / 4).SelectMany(i => Chord(chords[i * 4], 5).Take(1).Select(p => new MusicNote(i * 4 * Bar, 8, p, .8f))), .14f, ring, delay: .5f));

            track.AddLayer(Synth("motif", ArpPluck(.25f, 2000f), Repeat(Melody("G#5:1 E5:1 C#5:1 B4:1 G#5:1 E5:1 C#5:1 B4:1 G#5:1 E5:1 C#5:1 B4:1 A4:1 B4:1 C#5:1 E5:1"), Bar, bars),
                .12f, split, pan: -.3f, delay: .25f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X...", bars), 1f, split));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x..o", bars), .26f, split));

            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 2800f), Melody(
                "G#5:4 E5:4 C#5:4 B4:4 | C#5:16 | A5:4 E5:4 C#5:4 E5:4 | A5:16 | F#5:4 A5:4 C#6:8 | B5:8 A5:8 | G#5:4 B#5:4 D#6:8 | G#5:16 | " +
                "G#5:4 E5:4 C#5:4 B4:4 | D#5:8 F#5:8 | E5:4 C#5:4 A4:8 | B#4:16 | C#6:6 B5:2 G#5:8 | F#5:8 D#5:8 | E5:8 C#5:8 | B#4:12 -:4 | " +
                "A5:8 C#6:8 | B5:8 D#6:8 | E6:12 C#6:4 | G#5:16 | F#5:4 A5:4 C#6:8 | B#5:4 D#6:4 G#6:8 | E6:8 C#6:8 | B#5:16 | " +
                "C#6:4 G#5:4 E5:4 C#5:4 | G#5:8 B5:8 | C#6:6 B5:2 A5:8 | F#5:8 D#6:8 | C#6:4 A5:4 F#5:8 | E6:4 C#6:4 A5:8 | G#5:16 | B#5:8 D#6:8", 0, 2, .82f),
                .26f, choir, delay: .28f));
            track.AddLayer(Synth("choir-hi", ChoirPad(2600f), Pad(chords, Bar, 4, .65f), .2f, choir, delay: .15f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16, 24), .2f, choir, pan: .2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23, 31), .42f, choir));
            return track;
        }
    }
}
