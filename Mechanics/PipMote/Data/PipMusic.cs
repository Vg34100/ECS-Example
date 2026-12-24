using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicInstruments;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// PIP &amp; MOTE's soundtrack (shared Mechanics/Audio/Music). Palette: a bright storybook band: glockenspiel and
    /// music box, pizzicato strings, a round bouncy bass, clarinet and whistle, woodblock, shaker and brushes.
    /// Rewritten 2026-12-24: arrangements of 1.5-2 minutes instead of 8-bar chip loops.
    /// <list type="bullet">
    /// <item>MAP (map and title): a strolling swing tune, C major, 112 BPM.</item>
    /// <item>LEVEL (meadow levels): bouncy and quick, F major, 132 BPM.</item>
    /// <item>GROVE (wooded levels): a perky D dorian clarinet tune over pizzicato, 116 BPM.</item>
    /// <item>CAVE (underground): tiptoeing pizzicato and celesta drips, A minor, 96 BPM.</item>
    /// <item>BOSS (THORNBACK): timpani, horn stabs, a glockenspiel alarm theme, D minor, 156 BPM.</item>
    /// </list>
    /// The player is only created when sound is on.
    /// </summary>
    public static class PipMusic
    {
        public const string Map = "pip-map", Level = "pip-level", Cave = "pip-cave", Boss = "pip-boss";
        /// <summary>Added 2026-12-24: a second outdoor level style; levels pick it through <c>PipLevelDef.Music</c>.</summary>
        public const string Grove = "pip-grove";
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

        public static IEnumerable<MusicTrack> All() => new[] { CreateMap(), CreateLevel(), CreateCave(), CreateBoss(), CreateGrove() };

        public static IReadOnlyList<MusicShowcaseRender> Showcase()
        {
            var all = All().ToArray();
            return all.Select(t => MusicShowcaseRender.Once(t.Name + ".wav", t, .5f)).ToArray();
        }

        private static MusicLayer Ins(string name, SynthPatch patch, float gain, float pan = 0f, float delay = 0f, float reverb = .2f) =>
            MusicLayer.Instrument(name, patch, gain, 0, pan, delay, reverb);

        private static MusicLayer Kit(string name, DrumSound sound, float gain, float pan = 0f, float reverb = .1f) =>
            MusicLayer.Drums(name, sound, gain, 0, pan, reverb);

        private static MusicTrack Stage(string name, float bpm, float swing, float size = .5f, float mix = .18f) => new MusicTrack(name)
        {
            Bpm = bpm, Swing = swing, DelayBeats = .5f, DelayFeedback = .25f, DelayMix = .25f, DelayTone = 3500f, TargetPeak = .82f,
            ReverbMix = mix, ReverbSize = size, ReverbDamp = .4f,
        };

        // ------------------------------------------------------------------ MAP

        /// <summary>MAP: C major swing, 112 BPM, intro A A B C A outro = 44 bars (~94 s).</summary>
        public static MusicTrack CreateMap()
        {
            var t = Stage(Map, 112f, .16f);
            t.AddLayer(Ins("glock", Glockenspiel(), .22f, pan: .2f, delay: .15f, reverb: .3f));
            t.AddLayer(Ins("pizz", Pizzicato(), .34f, pan: -.25f));
            t.AddLayer(Ins("bass", BouncyBass(), .32f, reverb: .05f));
            t.AddLayer(Ins("clarinet", Clarinet(), .26f, pan: -.1f, reverb: .25f));
            t.AddLayer(Ins("box", MusicBox(), .2f, pan: .3f, delay: .2f, reverb: .35f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .32f, reverb: 0f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .22f, pan: -.35f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .2f, pan: .4f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .28f));

            var a = new[] { "C", "Am", "F", "G", "C", "Em", "F", "G" };
            var b = new[] { "F", "G", "Em", "Am", "Dm", "G", "C", "C7" };
            var c = new[] { "Am", "F", "C", "G", "Am", "F", "D7", "G" };
            string tune = "G5:2 E5:2 C5:2 E5:2 G5:4 A5:2 G5:2 | F5:2 A5:2 C6:4 A5:4 E5:4 | F5:2 E5:2 D5:2 C5:2 A4:4 C5:4 | D5:4 G5:4 B4:8 | " +
                          "G5:2 E5:2 C5:2 E5:2 G5:4 C6:2 B5:2 | B5:4 G5:4 E5:8 | A5:2 G5:2 F5:2 E5:2 D5:4 F5:4 | E5:4 D5:4 C5:8";
            void Stroll(MusicSection s)
            {
                s.EveryBar("kick", "X.......X.......");
                s.EveryBar("wood", "....x.......x...", 77);
                s.EveryBarWithFill("shaker", "x.x.x.x.x.x.x.x.", "x.x.x.x.xxxxxxxx");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 2, s =>
                {
                    s.Add("pizz", Arp(new[] { "C", "G" }, Bar, 2, new[] { 0, 1, 2, 1 }, 4, 1, .55f));
                    s.Add("wood", Steps("x...x...x.x.x.x.", 77, Bar));
                })
                .Section("A", 8, s =>
                {
                    s.Add("bass", Bass(a, Bar, "R...5...R...5.3.", 2));
                    s.Add("pizz", Comp(a, Bar, "....x.......x...", 4, 1, .55f));
                    var m = Melody(tune, 0, 2, .78f);
                    s.Add("glock", s.Pass == 0 ? m : Vary(m, "C", MusicHarmony.Major, .2f, 6));
                    if (s.Pass > 0) s.Add("clarinet", Octave(Velocity(m, .7f), -1));
                    Stroll(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("bass", Bass(b, Bar, "R.R.5...R.R.5...", 2));
                    s.Add("pizz", Arp(b, Bar, 2, new[] { 0, 1, 2, 1 }, 4, 1, .5f));
                    s.Add("clarinet", Melody("A4:4 C5:4 F5:8 | D5:4 G5:4 B5:8 | G5:4 E5:4 B4:8 | C5:4 E5:4 A5:8 | F5:4 A5:4 D6:8 | B5:4 G5:4 D5:8 | E5:4 G5:4 C6:8 | Bb5:12 -:4", 0, 2, .76f));
                    s.Add("glock", Steps("x", 84, 6 * Bar).Concat(Steps("x", 82, 7 * Bar)));
                    Stroll(s);
                    s.EveryBar("brush", "....x.......x...");
                })
                .Section("C", 8, s =>
                {
                    s.Add("bass", Bass(c, Bar, "R.......5.......", 2));
                    s.Add("pizz", Comp(c, Bar, "x.......x.......", 4, 2, .45f));
                    s.Add("box", Melody("E6:4 C6:4 A5:8 | F5:4 A5:4 C6:8 | E6:4 G6:4 E6:8 | D6:16 | C6:4 E6:4 A6:8 | F6:4 E6:4 C6:8 | A5:4 C6:4 F#6:8 | G6:12 -:4", 0, 2, .7f));
                    s.EveryBar("shaker", "x...x...x...x...");
                    s.Add("wood", Fill(s.LastBar + 8, 2, 72, 74, 77, 79));
                })
                .Section("outro", 2, s =>
                {
                    s.Add("bass", Bass(new[] { "F", "G" }, Bar, "R...5...R...5...", 2));
                    s.Add("glock", Melody("A5:4 C6:4 F6:8 | D6:4 B5:4 G5:8", 0, 2, .6f));
                    s.EveryBar("kick", "X.......X.......");
                });
            song.Apply(t, "intro A A B C A outro");
            return t;
        }

        // ------------------------------------------------------------------ LEVEL

        /// <summary>LEVEL (meadow): F major, 132 BPM, intro A A B C A B outro = 56 bars (~102 s).</summary>
        public static MusicTrack CreateLevel()
        {
            var t = Stage(Level, 132f, .08f);
            t.AddLayer(Ins("glock", Glockenspiel(), .22f, pan: .2f, delay: .1f, reverb: .25f));
            t.AddLayer(Ins("pizz", Pizzicato(), .32f, pan: -.25f));
            t.AddLayer(Ins("bass", BouncyBass(), .27f, reverb: .05f));
            t.AddLayer(Ins("kalimba", Kalimba(), .22f, pan: -.35f, delay: .15f, reverb: .25f));
            t.AddLayer(Ins("whistle", Flute(), .28f, pan: .05f, reverb: .3f));
            t.AddLayer(Ins("clarinet", Clarinet(), .2f, pan: .3f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .24f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .38f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .2f, pan: .4f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .2f, pan: -.4f));

            var a = new[] { "F", "C", "Dm", "Bb", "F", "C", "Bb", "C" };
            var b = new[] { "Bb", "C", "Am", "Dm", "Gm", "C", "F", "F" };
            var c = new[] { "Dm", "Bb", "F", "C", "Dm", "Bb", "Gm", "C" };
            string tune = "C6:2 A5:2 F5:2 A5:2 C6:2 D6:2 C6:4 | G5:2 C6:2 E6:4 D6:2 C6:2 G5:4 | A5:2 D6:2 F6:4 E6:2 D6:2 A5:4 | Bb5:4 D6:4 F5:8 | " +
                          "C6:2 A5:2 F5:2 A5:2 C6:2 F6:2 E6:4 | E6:2 D6:2 C6:2 G5:2 E5:4 G5:4 | F5:2 G5:2 A5:2 Bb5:2 D6:4 C6:4 | C6:8 -:8";
            void Bounce(MusicSection s)
            {
                s.EveryBar("kick", "X...X...X...X...");
                s.EveryBarWithFill("brush", "....x.......x...", "....x.......xxxx");
                s.EveryBar("shaker", "x.xxx.xxx.xxx.xx");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c4 = new[] { "F", "C", "Bb", "C" };
                    s.Add("bass", Bass(c4, Bar, "R.R.O.R.R.R.O.5.", 2));
                    s.Add("pizz", Comp(c4, Bar, "..x...x...x...x.", 4, 1, .5f));
                    s.EveryBar("kick", "X...X...X...X...");
                    s.Add("wood", Steps("x.x.x.x.xxxxxxxx", 79, 3 * Bar));
                })
                .Section("A", 8, s =>
                {
                    s.Add("bass", Bass(a, Bar, "R.R.O.R.R.R.O.5.", 2));
                    s.Add("pizz", Comp(a, Bar, "..x...x...x...x.", 4, 1, .5f));
                    var m = Melody(tune, 0, 2, .8f);
                    s.Add("glock", m);
                    if (s.Pass > 0) s.Add("kalimba", Echo(m, 2, .5f, -12));
                    Bounce(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("bass", Bass(b, Bar, "R...R.5.R...R.5.", 2));
                    s.Add("pizz", Arp(b, Bar, 2, new[] { 0, 1, 2, 3 }, 4, 1, .45f));
                    s.Add("whistle", Melody("D5:4 F5:4 Bb5:8 | C6:4 Bb5:2 A5:2 G5:8 | A5:4 C6:4 E6:4 C6:4 | D6:8 A5:8 | G5:4 Bb5:4 D6:4 Bb5:4 | C6:4 E6:4 G6:8 | F6:4 C6:4 A5:4 C6:4 | F6:12 -:4", 0, 2, .78f));
                    s.Add("clarinet", Melody("F4:16 | G4:16 | E4:16 | F4:16 | D4:16 | E4:16 | F4:16 | A4:16", 0, 2, .5f));
                    Bounce(s);
                })
                .Section("C", 8, s =>
                {
                    s.Add("bass", Bass(c, Bar, "R.......R.......", 2));
                    s.Add("pizz", Arp(c, Bar, 4, new[] { 0, 2, 1, 2 }, 4, 2, .45f));
                    string call = "D6:4 A5:4 F5:4 A5:4 | Bb5:4 D6:4 F6:8 | -:16 | -:16";
                    string answer = "-:16 | -:16 | F6:4 C6:4 A5:4 C6:4 | E6:4 G6:4 C6:8";
                    s.Add("kalimba", Repeat(Melody(call, 0, 2, .7f), 4 * Bar, 2));
                    s.Add("glock", Repeat(Melody(answer, 0, 2, .7f), 4 * Bar, 2));
                    s.EveryBar("kick", "X.......X.......");
                    s.EveryBar("wood", "..x...x...x...x.", 76);
                    s.Add("brush", Roll(s.LastBar, 16, 1, .2f, .9f));
                })
                .Section("outro", 4, s =>
                {
                    var c4 = new[] { "Bb", "C", "F", "F" };
                    s.Add("bass", Bass(c4, Bar, "R.R.O.R.R.R.O.5.", 2));
                    s.Add("glock", Melody("D6:4 F6:4 Bb6:8 | G6:4 E6:4 C6:8 | A6:4 F6:4 C6:8 | F6:8 -:8", 0, 2, .7f));
                    Bounce(s);
                });
            song.Apply(t, "intro A A B C A B outro");
            return t;
        }

        // ------------------------------------------------------------------ GROVE

        /// <summary>GROVE (wooded levels): D dorian, 116 BPM, intro A A B A B outro = 48 bars (~99 s).</summary>
        public static MusicTrack CreateGrove()
        {
            var t = Stage(Grove, 116f, .12f, .55f, .2f);
            t.AddLayer(Ins("clarinet", Clarinet(), .3f, pan: -.1f, reverb: .25f));
            t.AddLayer(Ins("pluck", BrightPluck(), .4f, pan: .25f, delay: .15f, reverb: .25f));
            t.AddLayer(Ins("pizz", Pizzicato(), .32f, pan: -.3f));
            t.AddLayer(Ins("bass", UprightBass(), .46f, reverb: .05f));
            t.AddLayer(Ins("box", MusicBox(), .16f, pan: .35f, reverb: .35f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .3f, reverb: 0f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .24f, pan: .4f));
            t.AddLayer(Kit("rim", DrumSound.Rim, .22f, pan: -.2f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .2f, pan: .3f));

            var a = new[] { "Dm7", "G", "Dm7", "G", "Am7", "Em7", "F", "G" };
            var b = new[] { "Bbmaj7", "C", "Am7", "Dm7", "Bbmaj7", "C", "Asus4", "A" };
            string tune = "D5:3 F5:1 A5:4 G5:2 F5:2 E5:4 | D5:2 E5:2 F5:2 G5:2 B5:8 | A5:3 F5:1 D5:4 F5:2 A5:2 C6:4 | B5:4 G5:4 D5:8 | " +
                          "C6:3 B5:1 A5:4 G5:2 E5:2 C5:4 | B4:2 C5:2 D5:2 E5:2 G5:8 | A5:4 F5:4 C5:4 F5:4 | G5:8 D5:8";
            void Hop(MusicSection s)
            {
                s.EveryBar("kick", "X.....x...X.....");
                s.EveryBarWithFill("rim", "....x.......x...", "....x.......x.xx");
                s.EveryBar("wood", "..x.....x.x.....", 74);
                s.EveryBar("shaker", "x.x.x.x.x.x.x.x.");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c4 = new[] { "Dm7", "G", "Dm7", "G" };
                    s.Add("pizz", Arp(c4, Bar, 2, new[] { 0, 2, 1, 3 }, 4, 1, .5f));
                    s.Add("bass", Bass(c4, Bar, "R.....5.R.......", 2));
                    s.Add("wood", Steps("x.x.x.x.x.xxx.x.", 74, 3 * Bar));
                })
                .Section("A", 8, s =>
                {
                    s.Add("pizz", Arp(a, Bar, 2, new[] { 0, 2, 1, 3 }, 4, 1, .5f));
                    s.Add("bass", Bass(a, Bar, "R.....5.R...3...", 2));
                    var m = Melody(tune, 0, 2, .78f);
                    s.Add("clarinet", s.Pass == 0 ? m : Vary(m, "C", MusicHarmony.Major, .2f, 3));
                    if (s.Pass > 0) s.Add("pluck", Echo(m, 4, .5f, 12));
                    Hop(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("pizz", Comp(b, Bar, "x..x..x...x..x..", 4, 1, .45f));
                    s.Add("bass", Bass(b, Bar, "R..R..5.R..R..5.", 2));
                    s.Add("pluck", Melody("F5:4 A5:4 D6:8 | E6:4 C6:4 G5:8 | A5:4 C6:4 E6:4 C6:4 | D6:8 A5:8 | F5:2 G5:2 A5:4 D6:4 A5:4 | G5:4 C6:4 E6:8 | D6:4 A5:4 E5:4 A5:4 | C#6:12 -:4", 0, 2, .78f));
                    s.Add("clarinet", Melody("D5:16 | E5:16 | C5:16 | A4:16 | D5:16 | E5:16 | D5:16 | C#5:16", 0, 2, .45f));
                    s.Add("box", Steps("x", 86, 3 * Bar).Concat(Steps("x", 86, 7 * Bar)));
                    Hop(s);
                })
                .Section("outro", 4, s =>
                {
                    var c4 = new[] { "Am7", "Em7", "F", "G" };
                    s.Add("pizz", Arp(c4, Bar, 2, new[] { 0, 2, 1, 3 }, 4, 1, .45f));
                    s.Add("bass", Bass(c4, Bar, "R.......5.......", 2));
                    s.Add("box", Melody("E6:4 C6:4 A5:8 | B5:4 G5:4 E5:8 | A5:4 F5:4 C6:8 | B5:8 D6:8", 0, 2, .55f));
                    s.EveryBar("kick", "X.......X.......");
                });
            song.Apply(t, "intro A A B A B outro");
            return t;
        }

        // ------------------------------------------------------------------ CAVE

        /// <summary>CAVE: A minor, 96 BPM, A A B A C = 40 bars (~100 s). Tiptoeing pizzicato, celesta drips.</summary>
        public static MusicTrack CreateCave()
        {
            var t = Stage(Cave, 96f, .1f, .8f, .3f);
            t.DelayFeedback = .4f; t.DelayMix = .35f; t.DelayBeats = .75f;
            t.TargetPeak = .78f;
            t.AddLayer(Ins("pizz", Pizzicato(), .4f, pan: -.2f, reverb: .25f));
            t.AddLayer(Ins("clarinet", Clarinet(), .28f, pan: .1f, reverb: .35f));
            t.AddLayer(Ins("celesta", Celesta(), .22f, pan: .3f, delay: .35f, reverb: .45f));
            t.AddLayer(Ins("pad", WarmPad(700f), .14f, reverb: .5f));
            t.AddLayer(Ins("bass", SoftBass(), .3f, reverb: .1f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .26f, pan: .15f, reverb: .3f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .16f, pan: -.4f, reverb: .3f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .4f, reverb: .1f));

            var a = new[] { "Am", "Am", "Dm", "E7", "Am", "F", "Dm", "E" };
            var b = new[] { "F", "G", "Em", "Am", "Dm", "E", "Am", "Am" };
            var c = new[] { "Am", "F", "Dm", "E", "Am", "F", "Dm", "E" };
            var song = new MusicArrangement(Bar)
                .Section("A", 8, s =>
                {
                    s.Add("pizz", Bass(a, Bar, "R.5.R.5.O.5.3.5.", 3));
                    s.Add("bass", Bass(a, Bar, "R-------........", 2));
                    s.Add("clarinet", Melody("E4:2 -:2 A4:2 -:2 C5:2 B4:2 A4:4 | G#4:2 -:2 E4:2 -:2 A4:8 | F4:2 -:2 A4:2 -:2 D5:2 C5:2 A4:4 | G#4:4 B4:4 E5:8 | " +
                                             "E4:2 -:2 A4:2 -:2 C5:2 E5:2 A5:4 | F5:4 E5:2 D5:2 C5:8 | D5:2 C5:2 B4:2 A4:2 F4:4 D4:4 | E4:12 -:4", 0, 2, s.Pass == 0 ? .62f : .72f));
                    if (s.Pass > 0) s.Add("celesta", Arp(a, Bar, 4, new[] { 2, 4, 3, 5 }, 5, 2, .4f));
                    s.EveryBar("kick", "X.......X.......");
                    s.EveryBar("wood", "......x.......x.", 81);
                    s.Add("tom", Steps("x", 45, s.LastBar + 8).Concat(Steps("x", 43, s.LastBar + 12)));
                })
                .Section("B", 8, s =>
                {
                    s.Add("pad", Pad(b, Bar, 3, .5f));
                    s.Add("pizz", Bass(b, Bar, "R...5...R...5...", 3));
                    s.Add("celesta", Melody("A5:4 C6:4 F6:8 | G5:4 B5:4 D6:8 | E6:4 B5:4 G5:8 | A5:4 C6:4 E6:8 | F6:4 D6:4 A5:8 | G#5:4 B5:4 E6:8 | C6:4 B5:4 A5:4 E5:4 | A5:12 -:4", 0, 2, .74f));
                    s.Add("clarinet", Melody("C4:16 | D4:16 | B3:16 | C4:16 | A3:16 | B3:16 | C4:16 | A3:16", 0, 2, .45f));
                    s.EveryBar("kick", "X...............");
                    s.EveryBar("tom", "..........o.....", 45);
                })
                .Section("C", 8, s =>
                {
                    s.Add("pad", Pad(c, Bar, 3, .45f));
                    s.Add("bass", Bass(c, Bar, "R---------------", 2));
                    s.Add("celesta", Melody("E6:4 -:12 | C6:4 -:12 | A5:4 -:4 D6:4 -:4 | B5:16 | E6:4 -:12 | C6:4 -:4 A5:4 -:4 | F6:4 -:4 D6:4 -:4 | G#5:16", 0, 2, .55f));
                    s.Add("tom", Fill(s.LastBar + 4, 3, 50, 48, 45, 43));
                });
            song.Apply(t, "A A B A C");
            return t;
        }

        // ------------------------------------------------------------------ BOSS

        /// <summary>BOSS (THORNBACK): D minor, 156 BPM, intro A A B C A B D turn = 64 bars (~98 s).</summary>
        public static MusicTrack CreateBoss()
        {
            var t = Stage(Boss, 156f, 0f, .45f, .15f);
            t.TargetPeak = .86f;
            t.AddLayer(Kit("timp", DrumSound.Timpani, .28f, reverb: .2f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .28f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .45f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .22f, pan: .35f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .3f, pan: -.2f));
            t.AddLayer(Ins("pizz", Pizzicato(), .34f, pan: -.25f));
            t.AddLayer(Ins("bass", BouncyBass(), .33f, reverb: .05f));
            t.AddLayer(Ins("horn", Horn(), .22f, pan: .1f, reverb: .25f));
            t.AddLayer(Ins("glock", Glockenspiel(), .2f, pan: .3f, reverb: .25f));
            t.AddLayer(Ins("clarinet", Clarinet(), .24f, pan: -.1f));
            t.AddLayer(Ins("pluck", BrightPluck(), .2f, pan: .2f));
            t.AddLayer(Ins("strings", StringPad(1600f), .1f, reverb: .3f));

            var a = new[] { "Dm", "Dm", "Bb", "C", "Dm", "Dm", "Bb", "A" };
            var b = new[] { "Gm", "A", "Dm", "Dm", "Gm", "A", "Bb", "A" };
            var c = new[] { "Dm", "Eb", "Dm", "Eb", "Dm", "Eb", "Dm", "A" };
            var d = new[] { "F", "C", "Dm", "Bb", "F", "C", "Bb", "A" };
            string tune = "D6:2 -:2 D6:2 A5:2 F5:2 A5:2 D6:4 | C6:2 -:2 C6:2 G5:2 E5:2 G5:2 C6:4 | Bb5:2 A5:2 G5:2 F5:2 D5:4 F5:4 | E5:4 G5:4 C6:8 | " +
                          "D6:2 -:2 D6:2 A5:2 F5:2 A5:2 D6:4 | F6:2 E6:2 D6:2 C6:2 A5:8 | Bb5:4 D6:4 F6:4 D6:4 | C#6:8 A5:8";
            void Charge(MusicSection s)
            {
                s.EveryBar("kick", "X.....X.X.....X.");
                s.EveryBarWithFill("brush", "....X.......X...", "....X.......XXXX");
                s.EveryBar("wood", "..x...x...x...x.", 79);
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    s.Add("timp", Repeat(Steps("X.x.X.x.", 38), 8, 6).Concat(Roll(3 * Bar, 16, 1, .3f, 1f, 33)));
                    s.Add("strings", Pad(new[] { "Dm", "Dm", "Eb", "A" }, Bar, 3, .5f));
                    s.Add("pizz", Repeat(Steps("x.x.x.x.x.x.x.x.", 50), Bar, 4));
                })
                .Section("A", 8, s =>
                {
                    s.Add("bass", Bass(a, Bar, "R.R.R.R.R.R.5.O.", 2));
                    s.Add("pizz", Arp(a, Bar, 2, new[] { 0, 1, 2, 1 }, 4, 1, .5f));
                    var m = Melody(tune, 0, 2, .82f);
                    s.Add("glock", m);
                    if (s.Pass > 0) s.Add("clarinet", Octave(Velocity(m, .85f), -1));
                    s.Add("horn", Comp(a, Bar, "X.....X.........", 3, 3, .7f));
                    s.Add("timp", Repeat(Steps("X.......x.......", 38), Bar * 2, 4));
                    Charge(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("bass", Bass(b, Bar, "R.R.O.R.R.R.5.O.", 2));
                    s.Add("pizz", Arp(b, Bar, 2, new[] { 0, 2, 1, 2 }, 4, 1, .45f));
                    s.Add("horn", Melody("G4:4 Bb4:4 D5:8 | E5:4 C#5:4 A4:8 | F5:4 E5:4 D5:4 A4:4 | D5:16 | G5:4 F5:4 E5:4 D5:4 | C#5:4 E5:4 A5:8 | Bb5:4 A5:4 G5:4 F5:4 | E5:8 C#5:8", 0, 2, .78f));
                    s.Add("strings", Pad(b, Bar, 4, .45f));
                    s.Add("glock", Steps("x...x...", 86, 3 * Bar).Concat(Steps("x...x...", 85, 7 * Bar)));
                    Charge(s);
                    s.Add("tom", Fill(s.LastBar + 8, 2, 50, 47, 45, 43));
                })
                .Section("C", 8, s =>
                {
                    s.Add("timp", Repeat(Steps("X.......X..x....", 38), Bar, 8));
                    s.Add("bass", Bass(c, Bar, "R-------R---R---", 2));
                    s.Add("strings", Pad(c, Bar, 3, .55f));
                    s.Add("glock", Repeat(Melody("-:8 G#6:2 -:6 | -:8 A6:2 -:6", 0, 2, .6f), 2 * Bar, 4));
                    s.Add("clarinet", Melody("D4:8 Eb4:8 | D4:16 | F4:8 Eb4:8 | D4:16 | A4:8 Bb4:8 | A4:16 | G4:4 F4:4 Eb4:8 | C#4:16", 0, 2, .7f));
                    s.EveryBar("kick", "X.......X.......");
                })
                .Section("D", 8, s =>
                {
                    s.Add("bass", Bass(d, Bar, "R.R.R.R.5.5.O.O.", 2));
                    s.Add("pluck", Arp(d, Bar, 1, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 4, 1, .5f));
                    s.Add("horn", Melody("A4:16 | G4:16 | F4:16 | F4:16 | A4:16 | G4:16 | F4:16 | E4:16", 0, 2, .7f));
                    s.Add("glock", Melody("C6:4 A5:4 F5:8 | E5:4 G5:4 C6:8 | D6:4 F6:4 A6:8 | F6:8 D6:8 | C6:4 F6:4 A6:8 | G6:4 E6:4 C6:8 | D6:4 Bb5:4 F5:4 Bb5:4 | C#6:8 E6:8", 0, 2, .72f));
                    Charge(s);
                })
                .Section("turn", 4, s =>
                {
                    s.Add("strings", Pad(new[] { "A", "A", "A", "A7" }, Bar, 3, .6f));
                    s.Add("timp", Roll(0, 64, 1, .2f, 1f, 33));
                    s.Add("horn", Steps("X...............X...............X.......X.......", 57, 0, 4));
                    s.Add("tom", Fill(3 * Bar, 2, 52, 50, 47, 45, 43, 41, 40, 38));
                });
            song.Apply(t, "intro A A B C A B D turn");
            return t;
        }
    }
}
