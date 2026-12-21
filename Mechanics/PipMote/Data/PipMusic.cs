using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// PIP &amp; MOTE's soundtrack as data for the shared procedural music player: MAP (light, walking), LEVEL (bouncy),
    /// CAVE (sparse, low), BOSS (driving). Bright square/triangle chip voices. The player is only created when sound is on.
    /// </summary>
    public static class PipMusic
    {
        public const string Map = "pip-map", Level = "pip-level", Cave = "pip-cave", Boss = "pip-boss";
        private const int Bar = 16;

        private static ProceduralMusicPlayer _player;
        /// <summary>The shared player, or null while silent (autoplay, tests).</summary>
        public static ProceduralMusicPlayer Player
        {
            get
            {
                if (AudioOutput.Silent) return null;
                if (_player == null)
                {
                    _player = new ProceduralMusicPlayer { CrossfadeSeconds = 1.2f, StemFadeSeconds = 1.5f };
                    _player.LoadAsync(All());
                }
                return _player;
            }
        }

        public static IEnumerable<MusicTrack> All() => new[] { CreateMap(), CreateLevel(), CreateCave(), CreateBoss() };

        private static SynthPatch Chip(SynthWave wave, float decay = .18f, float sustain = .5f, float width = .5f) => new SynthPatch
        {
            Wave = wave, PulseWidth = width, Attack = .004f, Decay = decay, Sustain = sustain, Release = .08f, Cutoff = 7000f, Gain = 1f,
        };

        private static MusicLayer Synth(string name, SynthPatch patch, IEnumerable<MusicNote> notes, float gain, float delay = 0f)
        {
            var layer = new MusicLayer(name) { Patch = patch, Gain = gain, DelaySend = delay };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static MusicLayer Drum(string name, DrumSound sound, IEnumerable<MusicNote> notes, float gain)
        {
            var layer = new MusicLayer(name) { Drum = sound, Gain = gain };
            layer.Notes.AddRange(notes);
            return layer;
        }

        private static List<MusicNote> EveryBar(string pattern, int bars) => Repeat(Steps(pattern), Bar, bars);

        public static MusicTrack CreateMap()
        {
            var track = new MusicTrack(Map) { Bpm = 104f, Bars = 8, Swing = .12f, DelayMix = .3f };
            var chords = new[] { "C", "Am", "F", "G", "C", "Em", "F", "G" };
            track.AddLayer(Synth("bass", Chip(SynthWave.Triangle, .2f, .6f), Bass(chords, Bar, "R...5...R...5.3.", 2), .5f));
            track.AddLayer(Synth("arp", Chip(SynthWave.Pulse, .12f, .2f, .25f), Arp(chords, Bar, 2, new[] { 0, 1, 2, 1 }, 4), .18f, .2f));
            track.AddLayer(Synth("lead", Chip(SynthWave.Square, .25f, .5f), Melody(
                "E5:4 G5:2 E5:2 D5:4 C5:4 | A4:4 C5:2 E5:2 D5:8 | F5:4 E5:2 D5:2 C5:4 A4:4 | B4:4 D5:4 G5:8 |" +
                "E5:4 G5:2 E5:2 D5:4 C5:4 | B4:4 E5:2 G5:2 E5:8 | F5:4 A5:2 F5:2 E5:4 C5:4 | D5:4 B4:4 C5:8"), .2f, .25f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("x.......x.......", 8), .5f));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("..x...x...x...x.", 8), .18f));
            return track;
        }

        public static MusicTrack CreateLevel()
        {
            var track = new MusicTrack(Level) { Bpm = 140f, Bars = 8, Swing = .08f, DelayMix = .25f };
            var chords = new[] { "F", "G", "Em", "Am", "F", "G", "C", "C" };
            track.AddLayer(Synth("bass", Chip(SynthWave.Triangle, .12f, .4f), Bass(chords, Bar, "R.RO5.R.R.RO5.3.", 2), .55f));
            track.AddLayer(Synth("chords", Chip(SynthWave.Pulse, .1f, .1f, .3f), Arp(chords, Bar, 4, new[] { 0, 1, 2, 1 }, 4, 2), .17f));
            track.AddLayer(Synth("lead", Chip(SynthWave.Square, .14f, .45f), Melody(
                "A5:2 C6:2 A5:2 F5:2 G5:4 -:4 | B5:2 D6:2 B5:2 G5:2 A5:4 -:4 | G5:2 E5:2 G5:2 B5:2 C6:4 B5:4 | A5:8 E5:8 |" +
                "A5:2 C6:2 A5:2 F5:2 G5:4 -:4 | B5:2 D6:2 B5:2 G5:2 A5:4 -:4 | G5:4 E5:4 C5:4 D5:4 | C5:16"), .2f, .2f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("x...x...x...x...", 8), .55f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....x.......x...", 8), .3f));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("x.x.x.x.x.x.x.xo", 8), .14f));
            return track;
        }

        public static MusicTrack CreateCave()
        {
            var track = new MusicTrack(Cave) { Bpm = 92f, Bars = 8, DelayBeats = .75f, DelayFeedback = .45f, DelayMix = .5f };
            var chords = new[] { "Am", "Am", "F", "F", "Dm", "Dm", "E", "E" };
            track.AddLayer(Synth("bass", Chip(SynthWave.Triangle, .4f, .7f), Bass(chords, Bar, "R.......R.......", 2), .5f));
            track.AddLayer(Synth("drip", Chip(SynthWave.Triangle, .3f, 0f), Arp(chords, Bar, 4, new[] { 2, 0, 1, 4 }, 5), .12f, .5f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("x...........x...", 8), .35f));
            track.AddLayer(Drum("tom", DrumSound.Tom, EveryBar("..........o.....", 8), .2f));
            return track;
        }

        public static MusicTrack CreateBoss()
        {
            var track = new MusicTrack(Boss) { Bpm = 160f, Bars = 8, DelayMix = .2f };
            var chords = new[] { "Dm", "Dm", "Bb", "C", "Dm", "Dm", "Bb", "A" };
            track.AddLayer(Synth("bass", Chip(SynthWave.Square, .1f, .5f, .25f), Bass(chords, Bar, "RRORRROR5R5RRO5R", 2), .4f));
            track.AddLayer(Synth("lead", Chip(SynthWave.Square, .12f, .5f), Melody(
                "D5:2 F5:2 A5:4 G5:2 F5:2 E5:4 | D5:2 F5:2 A5:4 C6:8 | Bb5:4 A5:4 G5:4 F5:4 | G5:4 A5:4 E5:8 |" +
                "D5:2 F5:2 A5:4 G5:2 F5:2 E5:4 | D5:2 F5:2 A5:4 D6:8 | Bb5:4 A5:4 G5:4 Bb5:4 | A5:16"), .18f, .15f));
            track.AddLayer(Drum("kick", DrumSound.Kick, EveryBar("x..x..x.x..x..x.", 8), .55f));
            track.AddLayer(Drum("snare", DrumSound.Snare, EveryBar("....x.......x..x", 8), .32f));
            track.AddLayer(Drum("hat", DrumSound.ClosedHat, EveryBar("xxxxxxxxxxxxxxxx", 8), .1f));
            return track;
        }
    }
}
