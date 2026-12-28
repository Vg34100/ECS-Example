using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr2-finale: THE LAST WAVE, the Arcade final bosses' theme (ARCHITECT, FIREWALL, PRISM QUEEN). D minor, 146 bpm,
    /// round-1 engine; stems fade in as the final boss loses health. Rendered lazily (its own list, so the pinned
    /// <see cref="All"/> and <see cref="Everything"/> sets are unchanged).
    /// </summary>
    public static partial class VectorMusicTracks
    {
        public const string BossFinale = "boss-finale";

        private static IReadOnlyList<MusicTrack> _finale;
        /// <summary>The finale track (ProceduralMusicPlayer.AddLazy in VectorAudioSetup).</summary>
        public static IReadOnlyList<MusicTrack> Finale => _finale ??= new[] { CreateBossFinale() };

        public static MusicTrack CreateBossFinale()
        {
            var track = new MusicTrack(BossFinale) { Bpm = 146f, Bars = 32, DelayBeats = .75f, DelayFeedback = .38f, DelayMix = .4f, DelayTone = 3200f, TargetPeak = .89f };
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("rise"));
            track.Stems.Add(new MusicStem("fight", .25f, .35f));
            track.Stems.Add(new MusicStem("last", .6f, .7f));
            const int rise = 0, fight = 1, last = 2;
            var chords = Concat(
                ChordLoop(8, "Dm", "Dm", "Bb", "Bb", "Gm", "Gm", "A", "A"),
                ChordLoop(8, "Dm", "C", "Bb", "A", "Dm", "C", "Bb", "A"),
                ChordLoop(8, "Bb", "C", "Dm", "Dm", "Gm", "A", "Bb", "A"),
                ChordLoop(8, "Dm", "F", "Bb", "C", "Gm", "Bb", "Asus4", "A"));
            int bars = track.Bars;
            track.Harmony = new MusicHarmony("D", MusicHarmony.HarmonicMinor, chords);

            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("X..xX...X..xX.x.", bars), .4f, rise));
            track.AddLayer(Drum("hats", DrumSound.ClosedHat, EveryBar("x.x.X.x.x.x.X.x.", bars), .18f, rise, pan: -.2f));
            track.AddLayer(Synth("bass", PluckBass(380f, 1400f, .5f), Bass(chords, Bar, "R.RO R.RR R.RO R.5.", 1), .46f, rise));
            track.AddLayer(Synth("pad", ChoirPad(1500f), Pad(chords, Bar, 3, .7f), .24f, rise, delay: .08f));

            track.AddLayer(Synth("arp", ArpPluck(.22f, 2200f), Repeat(Melody("D5:1 F5:1 A5:1 D6:1 A5:1 F5:1 D5:1 A4:1 D5:1 F5:1 A5:1 C6:1 A5:1 F5:1 E5:1 C#5:1"), Bar, bars),
                .12f, fight, pan: .3f, delay: .25f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....X.......X..x", bars), 1f, fight));
            track.AddLayer(Drum("clap", DrumSound.Clap, EveryBar("....x.......x...", bars), .22f, fight));

            track.AddLayer(Synth("lead", Lead(SynthWave.Saw, 2900f), Melody(
                "D6:4 C6:4 A5:4 F5:4 | D5:16 | Bb5:4 A5:4 F5:4 D5:4 | G5:16 | G5:4 Bb5:4 D6:8 | C#6:16 | E6:8 C#6:8 | A5:16 | " +
                "D6:6 C6:2 A5:8 | C6:8 E5:8 | F5:4 D5:4 Bb4:8 | C#5:16 | D6:4 E6:4 F6:8 | E6:8 C6:8 | D6:8 Bb5:8 | A5:12 -:4 | " +
                "Bb5:8 D6:8 | C6:8 E6:8 | F6:12 D6:4 | A5:16 | G5:4 Bb5:4 D6:8 | C#6:4 E6:4 A6:8 | F6:8 D6:8 | C#6:16 | " +
                "D6:4 A5:4 F5:4 D5:4 | F5:8 A5:8 | Bb5:6 A5:2 G5:8 | E5:8 C#6:8 | D6:4 Bb5:4 G5:8 | F6:4 D6:4 Bb5:8 | A5:16 | C#6:8 E6:8", 0, 2, .82f),
                .25f, last, delay: .26f));
            track.AddLayer(Synth("pad-hi", ChoirPad(2500f), Pad(chords, Bar, 4, .6f), .18f, last, delay: .15f));
            track.AddLayer(Drum("crash", DrumSound.Crash, Crashes(0, 8, 16, 24), .2f, last, pan: .2f));
            track.AddLayer(Drum("toms", DrumSound.Tom, TomFills(7, 15, 23, 31), .4f, last));
            return track;
        }
    }
}
