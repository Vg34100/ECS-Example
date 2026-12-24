using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicInstruments;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// GARDEN CREW's soundtrack (shared Mechanics/Audio/Music). Palette: marimba, kalimba, music box, flute and clarinet,
    /// upright bass, brushes, shaker and woodblock, in a small warm room. Nothing here uses VECTOR's saw synth.
    /// Rewritten 2026-12-24 (the user: "too repetitive ... are we just reusing the vector music?"): every track is an
    /// arrangement of sections that runs 1.5-2 minutes before it repeats.
    /// <list type="bullet">
    /// <item>TITLE: music box and kalimba over a warm pad, F major, 84 BPM.</item>
    /// <item>DAY (morning): bouncy marimba, upright bass, brushes; flute and kalimba tunes. Stem "busy" (fights,
    /// carrying) adds shaker, rim and a clarinet counter line. C major, 108 BPM.</item>
    /// <item>AFTERNOON: lazier swing, vibraphone, nylon guitar and flute; same "busy" stem idea. D major, 96 BPM.</item>
    /// <item>DUSK (last minute): ticking woodblock clock, pizzicato, clarinet, a falling marimba line, A minor, 90 BPM.</item>
    /// <item>BOSS (IRONHORN): timpani, racing marimba, horn stabs, flute and clarinet in octaves, D minor, 140 BPM.</item>
    /// </list>
    /// </summary>
    public static class GardenMusic
    {
        public const string Title = "garden-title", Day = "garden-day", Dusk = "garden-dusk";
        /// <summary>Added 2026-12-24: the game still has to pick these (see the round-4 music report).</summary>
        public const string Afternoon = "garden-afternoon", Boss = "garden-boss";
        private const int Bar = 16;
        private const string Key = "C";

        private static IReadOnlyList<MusicTrack> _all;
        /// <summary>Title, Day, Dusk first (older code indexes them), then Afternoon and Boss.</summary>
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateTitle(), CreateDay(), CreateDusk(), CreateAfternoon(), CreateBoss() };

        public static IReadOnlyList<MusicShowcaseRender> Showcase() => new[]
        {
            MusicShowcaseRender.Once("garden-title.wav", All[0], 0f),
            MusicShowcaseRender.Once("garden-day-calm.wav", All[1], 0f),
            MusicShowcaseRender.Once("garden-day-busy.wav", All[1], 1f),
            MusicShowcaseRender.Once("garden-afternoon.wav", All[3], .5f),
            MusicShowcaseRender.Once("garden-dusk.wav", All[2], 0f),
            MusicShowcaseRender.Once("garden-boss.wav", All[4], 1f),
        };

        private static MusicLayer Ins(string name, SynthPatch patch, float gain, int stem = 0, float pan = 0f, float delay = 0f, float reverb = .3f) =>
            MusicLayer.Instrument(name, patch, gain, stem, pan, delay, reverb);

        private static MusicLayer Kit(string name, DrumSound sound, float gain, int stem = 0, float pan = 0f, float reverb = .15f) =>
            MusicLayer.Drums(name, sound, gain, stem, pan, reverb);

        private static MusicTrack Room(string name, float bpm, float swing, float size = .55f, float mix = .22f)
        {
            var track = new MusicTrack(name)
            {
                Bpm = bpm, Swing = swing, DelayBeats = .75f, DelayFeedback = .3f, DelayMix = .3f, DelayTone = 2800f, TargetPeak = .8f,
                ReverbMix = mix, ReverbSize = size, ReverbDamp = .5f,
            };
            return track;
        }

        private static void TwoStems(MusicTrack track, float from = .3f, float full = .7f)
        {
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("base"));
            track.Stems.Add(new MusicStem("busy", from, full));
        }

        // ------------------------------------------------------------------ TITLE

        /// <summary>TITLE: F major, 84 BPM, intro A B A bridge outro = 36 bars (~103 s).</summary>
        public static MusicTrack CreateTitle()
        {
            var t = Room(Title, 84f, .1f, .7f, .3f);
            t.AddLayer(Ins("box", MusicBox(), .26f, pan: .15f, delay: .25f, reverb: .5f));
            t.AddLayer(Ins("kalimba", Kalimba(), .26f, pan: -.25f, delay: .2f, reverb: .4f));
            t.AddLayer(Ins("flute", Flute(), .3f, pan: -.1f, reverb: .45f));
            t.AddLayer(Ins("guitar", NylonGuitar(), .26f, pan: .3f, reverb: .35f));
            t.AddLayer(Ins("pad", WarmPad(1100f), .13f, reverb: .5f));
            t.AddLayer(Ins("bass", SoftBass(), .26f, reverb: .1f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .16f, pan: .4f, reverb: .6f));

            string motif = "C6:2 A5:2 F5:2 A5:2 C6:4 D6:2 C6:2 | Bb5:4 A5:4 G5:8 | A5:2 F5:2 C5:2 F5:2 A5:4 Bb5:2 A5:2 | G5:12 -:4";
            var a = new[] { "Fmaj7", "Am7", "Bbmaj7", "C", "Fmaj7", "Dm7", "Gm7", "C" };
            var b = new[] { "Bbmaj7", "C", "Am7", "Dm7", "Gm7", "C", "F", "Csus4" };
            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    s.Add("box", Humanize(Melody(motif, 0, 2, .7f), .06f, 3));
                    s.Add("pad", Pad(new[] { "F", "F", "Bb", "C" }, Bar, 3, .4f));
                    s.Add("chime", Steps("x", 77));
                })
                .Section("A", 8, s =>
                {
                    s.Add("pad", Pad(a, Bar, 3, .55f));
                    s.Add("bass", Bass(a, Bar, "R-------5-------", 2));
                    s.Add("guitar", Humanize(Arp(a, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 2, 1 }, 3, 3, .55f), .08f, 11 + s.Pass));
                    var tune = Melody("A4:6 C5:2 F5:8 | E5:4 C5:4 A4:8 | D5:6 F5:2 Bb5:8 | G5:12 -:4 | A5:6 G5:2 F5:4 C5:4 | D5:6 E5:2 F5:8 | Bb4:4 D5:4 G5:4 F5:4 | E5:12 -:4", 0, 2, .72f);
                    if (s.Pass == 0) s.Add("flute", tune);
                    else { s.Add("box", Octave(Velocity(tune, .85f), 1)); s.Add("flute", Vary(tune, "F", MusicHarmony.Major, .2f, 5)); }
                })
                .Section("B", 8, s =>
                {
                    s.Add("pad", Pad(b, Bar, 3, .5f));
                    s.Add("bass", Bass(b, Bar, "R-------R---5---", 2));
                    s.Add("guitar", Humanize(Arp(b, Bar, 4, new[] { 0, 2, 1, 3 }, 3, 4, .5f), .08f, 21));
                    s.Add("kalimba", Humanize(Melody("D5:2 F5:2 A5:4 C6:4 A5:4 | E5:2 G5:2 C6:4 E6:4 C6:4 | C6:4 A5:4 E5:4 G5:4 | F5:8 A5:8 | " +
                                                      "G5:2 Bb5:2 D6:4 Bb5:4 G5:4 | E5:4 G5:4 C6:8 | A5:4 F5:4 C5:4 F5:4 | G5:12 -:4", 0, 2, .72f), .07f, 4));
                    s.Add("flute", Melody("F5:16 | E5:16 | E5:16 | F5:16 | D5:16 | E5:16 | C5:16 | C5:16", 0, 2, .42f));
                })
                .Section("bridge", 4, s =>
                {
                    var c = new[] { "Dm7", "Bbmaj7", "Gm7", "Csus4" };
                    s.Add("pad", Pad(c, Bar, 3, .6f));
                    s.Add("guitar", Strum("Dm7", 0, 16, 3, 1).Concat(Strum("Bbmaj7", Bar, 16, 3, 1)).Concat(Strum("Gm7", 2 * Bar, 16, 3, 1)).Concat(Strum("Csus4", 3 * Bar, 16, 3, 1)));
                    s.Add("chime", Steps("x...............x...............", 74));
                    s.Add("box", Melody("A5:8 F5:8 | D6:16 | Bb5:8 G5:8 | C6:16", 0, 2, .5f));
                })
                .Section("outro", 4, s =>
                {
                    s.Add("pad", Pad(new[] { "Fmaj7", "Bbmaj7", "Fmaj7", "Csus4" }, Bar, 3, .45f));
                    s.Add("box", Melody(motif, 0, 2, .6f));
                    s.Add("kalimba", Echo(Melody(motif, 0, 2, .6f), 3, .45f, -12));
                    s.Add("chime", Steps("x", 84, 3 * Bar));
                });
            song.Apply(t, "intro A B A bridge outro");
            return t;
        }

        // ------------------------------------------------------------------ DAY

        /// <summary>DAY: C major, 108 BPM, intro A A B bridge A B outro = 56 bars (~124 s). Stem "busy" from intensity .3 to .7.</summary>
        public static MusicTrack CreateDay()
        {
            var t = Room(Day, 108f, .14f);
            TwoStems(t);
            t.AddLayer(Ins("marimba", Marimba(), .22f, pan: .2f, reverb: .22f));
            t.AddLayer(Ins("bass", UprightBass(), .5f, reverb: .05f));
            t.AddLayer(Ins("kalimba", Kalimba(), .26f, pan: -.3f, delay: .2f, reverb: .3f));
            t.AddLayer(Ins("flute", Flute(), .34f, pan: -.1f, delay: .12f, reverb: .35f));
            t.AddLayer(Ins("pad", WarmPad(1200f), .1f, reverb: .4f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .5f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .4f, pan: -.1f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .2f, pan: -.35f));
            t.AddLayer(Ins("clarinet", Clarinet(), .24f, 1, pan: .25f, reverb: .3f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .26f, 1, pan: .35f));
            t.AddLayer(Kit("rim", DrumSound.Rim, .24f, 1, pan: .1f));

            var a = new[] { "C", "Am7", "Dm7", "G7", "C", "Am7", "F", "G" };
            var b = new[] { "F", "G", "Em7", "Am7", "Dm7", "G", "C", "C" };
            var br = new[] { "Am", "Em", "F", "C", "Dm", "Am", "F", "G" };
            string tuneA = "E5:3 G5:1 C6:4 B5:2 G5:2 E5:4 | A5:6 G5:2 E5:4 C5:4 | D5:2 E5:2 F5:4 A5:4 F5:4 | G5:8 -:4 D5:2 E5:2 | " +
                           "E5:3 G5:1 C6:4 D6:2 C6:2 B5:4 | A5:4 C6:4 E5:8 | F5:2 G5:2 A5:4 G5:2 F5:2 E5:2 D5:2 | G5:4 F5:2 E5:2 D5:8";

            void Groove(MusicSection s, bool full)
            {
                s.EveryBar("kick", full ? "X.......x.x....." : "X.......x.......");
                s.EveryBarWithFill("brush", "....x.......x...", "....x.......xoxx");
                s.EveryBar("wood", "......x.......x.", 79);
                s.EveryBarWithFill("shaker", ".x.x.x.x.x.x.x.x", ".x.x.x.xxxxxxxxx");
                s.EveryBar("rim", "....x.......x..o");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c = new[] { "C", "Am7", "F", "G" };
                    s.Add("marimba", Humanize(Arp(c, Bar, 2, new[] { 0, 2, 1, 2, 3, 2, 1, 2 }, 4, 2, .62f), .08f, 1));
                    s.Add("kalimba", Melody("-:16 | -:16 | C6:2 E6:2 G6:4 -:8 | B5:2 D6:2 G6:4 -:8", 0, 2, .55f));
                    s.Add("wood", Steps("x.x.x.x.", 79, 3 * Bar + 8));
                })
                .Section("A", 8, s =>
                {
                    s.Add("marimba", Humanize(Arp(a, Bar, 2, new[] { 0, 2, 1, 2, 3, 2, 1, 2 }, 4, 2, .6f), .08f, 10 + s.Pass));
                    s.Add("bass", Bass(a, Bar, "R---5--.R---3-5-", 2));
                    var tune = Melody(tuneA, 0, 2, .74f);
                    if (s.Pass == 0) s.Add("flute", tune);
                    else
                    {
                        s.Add("flute", Vary(tune, Key, MusicHarmony.Major, .22f, 9));
                        s.Add("kalimba", Echo(Slice(tune, 0, 4 * Bar), 4 * Bar + 2, .5f, -12));
                    }
                    s.Add("clarinet", Melody("C4:16 | C4:16 | A3:16 | B3:16 | C4:16 | E4:16 | F4:8 A4:8 | B4:8 D4:8", 0, 2, .5f));
                    Groove(s, s.Pass > 0);
                })
                .Section("B", 8, s =>
                {
                    s.Add("marimba", Humanize(Arp(b, Bar, 2, new[] { 0, 1, 2, 1, 0, 2, 1, 3 }, 4, 2, .55f), .08f, 30 + s.Pass));
                    s.Add("bass", Bass(b, Bar, "R--.R--.5--.3---", 2));
                    s.Add("pad", Pad(b, Bar, 3, .5f));
                    s.Add("kalimba", Humanize(Melody("A5:2 C6:2 A5:2 F5:2 G5:4 A5:4 | B5:2 D6:2 B5:2 G5:2 A5:4 B5:4 | G5:4 E5:4 B4:4 D5:4 | C5:6 E5:2 A5:8 | " +
                                                      "F5:2 A5:2 F5:2 D5:2 E5:4 F5:4 | G5:4 B5:4 D6:4 B5:4 | C6:8 G5:4 E5:4 | C5:8 -:8", 0, 2, .76f), .07f, 2));
                    s.Add("clarinet", Melody("F4:8 A4:8 | G4:8 B4:8 | G4:16 | E4:16 | F4:8 A4:8 | B4:8 D5:8 | C5:16 | E4:8 G4:8", 0, 2, .6f));
                    Groove(s, true);
                })
                .Section("bridge", 8, s =>
                {
                    s.Add("pad", Pad(br, Bar, 3, .65f));
                    s.Add("bass", Bass(br, Bar, "R-------5-------", 2));
                    s.Add("marimba", Humanize(Arp(br, Bar, 4, new[] { 0, 2, 1, 3 }, 4, 3, .5f), .08f, 40));
                    s.Add("flute", Melody("E5:12 D5:4 | B4:16 | C5:8 A4:8 | G4:16 | F4:8 A4:8 | C5:16 | A4:8 C5:8 | D5:12 -:4", 0, 2, .6f));
                    s.EveryBar("shaker", "x...x...x...x...");
                    s.EveryBar("rim", "........x.......");
                    s.Add("brush", Roll(s.LastBar + 8, 8, 1, .25f, .85f));
                })
                .Section("outro", 4, s =>
                {
                    var c = new[] { "C", "Am7", "F", "G" };
                    s.Add("marimba", Humanize(Arp(c, Bar, 2, new[] { 0, 2, 1, 2, 3, 2, 1, 2 }, 4, 2, .55f), .08f, 50));
                    s.Add("bass", Bass(c, Bar, "R-------R---5---", 2));
                    s.Add("flute", Melody("G5:4 E5:4 C5:8 | A4:16 | C5:4 A4:4 F4:8 | G4:8 -:8", 0, 2, .6f));
                    s.EveryBar("kick", "X...............");
                    s.EveryBarWithFill("brush", "........x.......", "....x...x.x.xxxx");
                });
            song.Apply(t, "intro A A B bridge A B outro");
            return t;
        }

        // ------------------------------------------------------------------ AFTERNOON

        /// <summary>AFTERNOON: D major, 96 BPM, lazy swing; intro A B A bridge B = 42 bars (~105 s). Stem "busy" as in DAY.</summary>
        public static MusicTrack CreateAfternoon()
        {
            var t = Room(Afternoon, 96f, .18f, .6f, .25f);
            TwoStems(t);
            t.AddLayer(Ins("vibes", Vibraphone(), .22f, pan: .2f, reverb: .35f));
            t.AddLayer(Ins("guitar", NylonGuitar(), .3f, pan: -.25f, reverb: .25f));
            t.AddLayer(Ins("flute", Flute(), .3f, pan: -.05f, delay: .15f, reverb: .35f));
            t.AddLayer(Ins("bass", UprightBass(), .42f, reverb: .05f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .42f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .36f, pan: .1f));
            t.AddLayer(Ins("clarinet", Clarinet(), .22f, 1, pan: .3f, reverb: .3f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .22f, 1, pan: -.35f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .18f, 1, pan: .4f));

            var a = new[] { "Dmaj7", "Bm7", "Em7", "A7", "Dmaj7", "F#m7", "Gmaj7", "A7" };
            var b = new[] { "Gmaj7", "F#m7", "Em7", "Dmaj7", "Gmaj7", "F#m7", "Em7", "A7" };
            var br = new[] { "Bm7", "G", "D", "A", "Bm7", "G", "Em7", "A7" };
            string tune = "F#5:4 A5:2 C#6:2 -:2 B5:2 A5:4 | F#5:6 D5:2 B4:8 | G5:4 B5:2 D6:2 -:2 C#6:2 B5:4 | A5:8 G5:2 E5:2 C#5:4 | " +
                          "F#5:4 A5:2 D6:2 -:2 E6:2 D6:4 | C#6:4 A5:4 F#5:8 | B5:2 A5:2 G5:2 F#5:2 E5:4 D5:4 | E5:12 -:4";

            void Groove(MusicSection s)
            {
                s.EveryBar("kick", "X.........x.....");
                s.EveryBarWithFill("brush", "o...x...o...x...", "o...x...o.x.xxxx");
                s.EveryBar("shaker", "x.xxx.xxx.xxx.xx");
                s.EveryBar("wood", "..........x.....", 76);
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 2, s =>
                {
                    s.Add("guitar", Strum("Dmaj7", 0, 16, 3, 1).Concat(Strum("A7", Bar, 16, 3, 1)));
                    s.Add("vibes", Melody("A5:4 F#5:4 D5:8 | C#5:4 E5:4 G5:8", 0, 2, .5f));
                })
                .Section("A", 8, s =>
                {
                    s.Add("vibes", Comp(a, Bar, "....x.....x.....", 4, 3, .5f));
                    s.Add("guitar", Humanize(Arp(a, Bar, 2, new[] { 0, 2, 1, 3, 2, 1, 2, 3 }, 3, 2, .5f), .08f, 60 + s.Pass));
                    s.Add("bass", Bass(a, Bar, "R---5-.-R---3---", 2));
                    var m = Melody(tune, 0, 2, .74f);
                    s.Add("flute", s.Pass == 0 ? m : Vary(m, "D", MusicHarmony.Major, .25f, 13));
                    s.Add("clarinet", Melody("D4:16 | D4:16 | E4:16 | E4:16 | D4:16 | C#4:16 | D4:16 | C#4:16", 0, 2, .45f));
                    Groove(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("guitar", Comp(b, Bar, "x.......x.x.....", 3, 4, .45f));
                    s.Add("bass", Bass(b, Bar, "R---R---5---3---", 2));
                    s.Add("vibes", Humanize(Melody("B5:4 D6:4 F#6:8 | E6:4 C#6:4 A5:8 | G5:4 B5:4 E6:4 D6:4 | C#6:8 A5:8 | " +
                                                    "B5:2 C#6:2 D6:4 B5:4 G5:4 | A5:4 F#5:4 C#5:8 | D5:4 E5:4 G5:4 B5:4 | A5:12 -:4", 0, 2, .72f), .07f, 6));
                    s.Add("flute", Melody("D5:16 | C#5:16 | B4:16 | A4:16 | D5:16 | C#5:16 | B4:16 | C#5:16", 0, 2, .38f));
                    Groove(s);
                })
                .Section("bridge", 8, s =>
                {
                    s.Add("guitar", br.SelectMany((c, i) => Strum(c, i * Bar, 8, 3, 1, .55f).Concat(Strum(c, i * Bar + 8, 8, 3, 1, .45f, true))));
                    s.Add("bass", Bass(br, Bar, "R-------5-------", 2));
                    s.Add("clarinet", Melody("D5:8 F#5:8 | B4:16 | A4:8 D5:8 | C#5:16 | D5:8 F#5:8 | G5:16 | E5:8 G5:8 | A5:12 -:4", 0, 2, .66f));
                    s.Add("vibes", Comp(br, Bar, "x...............", 4, 12, .4f));
                    s.EveryBar("kick", "X...............");
                    s.EveryBar("shaker", "x...x...x...x...");
                });
            song.Apply(t, "intro A B A bridge B");
            return t;
        }

        // ------------------------------------------------------------------ DUSK

        /// <summary>DUSK: A minor, 90 BPM, A A B C turn = 36 bars (~96 s). A clock ticks the whole way.</summary>
        public static MusicTrack CreateDusk()
        {
            var t = Room(Dusk, 90f, 0f, .65f, .26f);
            t.DelayFeedback = .4f;
            t.TargetPeak = .9f;
            t.AddLayer(Kit("tick", DrumSound.Woodblock, .22f, pan: .3f, reverb: .25f));
            t.AddLayer(Ins("pizz", Pizzicato(), .42f, pan: -.15f, reverb: .2f));
            t.AddLayer(Ins("marimba", Marimba(.5f), .3f, pan: .2f, delay: .3f, reverb: .3f));
            t.AddLayer(Ins("clarinet", Clarinet(), .3f, pan: -.1f, reverb: .35f));
            t.AddLayer(Ins("flute", Flute(), .28f, pan: .1f, reverb: .35f));
            t.AddLayer(Ins("kalimba", Kalimba(), .24f, pan: .35f, delay: .3f, reverb: .5f));
            t.AddLayer(Ins("pad", WarmPad(800f), .16f, reverb: .5f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .45f, reverb: 0f));
            t.AddLayer(Kit("timp", DrumSound.Timpani, .4f, reverb: .35f));

            var a = new[] { "Am", "Am", "F", "F", "Dm", "Dm", "E", "E7" };
            var b = new[] { "F", "G", "Em", "Am", "Dm", "E", "F", "E7" };
            var c = new[] { "Am", "F", "C", "G", "Am", "F", "E", "E" };
            void Clock(MusicSection s) => s.Add("tick", Repeat(Steps("x...o...x...o...").Select((n, i) => new MusicNote(n.Step, 1, i % 2 == 0 ? 84 : 79, n.Velocity)), Bar, s.Bars));

            var song = new MusicArrangement(Bar)
                .Section("A", 8, s =>
                {
                    Clock(s);
                    s.Add("pad", Pad(a, Bar, 3, .5f));
                    s.Add("pizz", Bass(a, Bar, "R.R.5.R.O.R.5.3.", 3));
                    s.Add("marimba", Melody("E5:4 D5:4 C5:4 B4:4 | A4:16 | F5:4 E5:4 D5:4 C5:4 | A4:16 | D5:4 C5:4 B4:4 A4:4 | F4:16 | B4:4 C5:4 D5:4 E5:4 | G#4:16", 0, 2, .6f));
                    if (s.Pass == 1)
                        s.Add("clarinet", Melody("A4:8 C5:4 B4:4 | A4:4 G#4:4 A4:8 | C5:8 D5:4 C5:4 | A4:16 | F5:8 E5:4 D5:4 | C5:4 B4:4 A4:8 | G#4:4 A4:4 B4:4 D5:4 | E5:16", 0, 2, .7f));
                    s.EveryBar("kick", "X.......X.......");
                    if (s.Pass == 1) s.Add("timp", Roll(s.LastBar + 8, 8, 1, .2f, .8f, 40));
                })
                .Section("B", 8, s =>
                {
                    Clock(s);
                    s.Add("pad", Pad(b, Bar, 3, .6f));
                    s.Add("pizz", Bass(b, Bar, "R.R.R.R.5.5.O.O.", 3));
                    s.Add("flute", Melody("A5:4 G5:4 F5:4 C5:4 | D5:4 G5:4 B5:8 | B5:4 G5:4 E5:4 B4:4 | C5:4 E5:4 A5:8 | F5:4 E5:4 D5:4 A4:4 | B4:4 D5:4 G#5:8 | A5:4 C6:4 F5:4 A5:4 | G#5:12 -:4", 0, 2, .74f));
                    s.Add("clarinet", Melody("F4:16 | G4:16 | E4:16 | E4:16 | F4:16 | G#4:16 | A4:16 | G#4:16", 0, 2, .45f));
                    s.EveryBar("kick", "X...X...X...X...");
                    s.Add("timp", Steps("X", 41).Concat(Steps("x", 40, 4 * Bar)).Concat(Roll(s.LastBar, 16, 1, .2f, .9f, 40)));
                })
                .Section("C", 8, s =>
                {
                    Clock(s);
                    s.Add("pad", Pad(c, Bar, 3, .45f));
                    s.Add("pizz", Bass(c, Bar, "R.......R.......", 3));
                    s.Add("kalimba", Melody("E6:4 -:4 C6:4 -:4 | A5:16 | G5:4 -:4 E5:4 -:4 | D5:16 | E6:4 -:4 C6:4 -:4 | A5:16 | B5:4 -:4 G#5:4 -:4 | E5:16", 0, 2, .6f));
                })
                .Section("turn", 4, s =>
                {
                    s.Add("tick", Repeat(Steps("x.o.x.o.x.o.x.o.", 84), Bar, 4));
                    s.Add("pad", Pad(new[] { "E", "E", "E7", "E7" }, Bar, 3, .6f));
                    s.Add("marimba", Repeat(Steps("x.x.x.x.x.x.x.x.", 64), Bar, 4).Concat(Repeat(Steps(".x.x.x.x.x.x.x.x", 68), Bar, 4)));
                    s.Add("timp", Roll(2 * Bar, 32, 1, .15f, 1f, 40));
                    s.Add("pizz", Steps("X", 40, 3 * Bar + 12));
                });
            song.Apply(t, "A A B C turn");
            return t;
        }

        // ------------------------------------------------------------------ BOSS

        /// <summary>BOSS (IRONHORN): D minor, 140 BPM, intro A A B C A B turn = 56 bars (~96 s).</summary>
        public static MusicTrack CreateBoss()
        {
            var t = Room(Boss, 140f, 0f, .5f, .18f);
            t.TargetPeak = .85f;
            t.AddLayer(Kit("timp", DrumSound.Timpani, .22f, reverb: .25f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .3f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .45f));
            t.AddLayer(Kit("rim", DrumSound.Rim, .3f, pan: .2f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .22f, pan: -.3f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .3f, pan: .15f));
            t.AddLayer(Ins("marimba", Marimba(.25f), .24f, pan: .25f, reverb: .2f));
            t.AddLayer(Ins("pizz", UprightBass(), .5f, reverb: .05f));
            t.AddLayer(Ins("horn", Horn(), .22f, pan: -.15f, reverb: .3f));
            t.AddLayer(Ins("strings", StringPad(1800f), .12f, reverb: .35f));
            t.AddLayer(Ins("flute", Flute(), .28f, pan: .1f, reverb: .3f));
            t.AddLayer(Ins("clarinet", Clarinet(), .24f, pan: -.1f, reverb: .3f));
            t.AddLayer(Ins("glock", Glockenspiel(), .16f, pan: .35f, reverb: .35f));

            var a = new[] { "Dm", "Dm", "Bb", "C", "Dm", "Dm", "Gm", "A" };
            var b = new[] { "Gm", "A", "Dm", "Bb", "Gm", "A", "Bb", "A" };
            var c = new[] { "Dm", "C", "Bb", "A", "Dm", "C", "Bb", "A" };
            string tuneA = "D5:3 F5:3 A5:2 G5:2 F5:2 E5:4 | D5:2 E5:2 F5:2 G5:2 A5:8 | Bb5:3 A5:3 G5:2 F5:4 D5:4 | E5:4 G5:4 C6:8 | " +
                           "D6:3 C6:3 A5:2 F5:4 A5:4 | G5:2 F5:2 E5:2 F5:2 D5:8 | Bb5:4 G5:4 D5:4 G5:4 | A5:8 C#6:4 E5:4";
            string tuneB = "G5:4 Bb5:4 D6:8 | C#6:4 A5:4 E5:8 | F5:4 A5:4 D6:4 A5:4 | Bb5:8 F5:8 | G5:2 A5:2 Bb5:4 D6:4 G5:4 | A5:4 C#6:4 E6:8 | D6:4 Bb5:4 F5:4 D5:4 | E5:8 A4:8";
            void Drive(MusicSection s)
            {
                s.EveryBar("kick", "X.....x...X.....");
                s.EveryBarWithFill("brush", "....X.......X...", "....X.......XXXX");
                s.EveryBar("rim", "..x...x...x...xo");
                s.Add("timp", Repeat(Steps("X.......x.......", 38), Bar * 2, s.Bars / 2));
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    s.Add("timp", Repeat(Steps("X..x..X.", 38), 8, 6).Concat(Roll(3 * Bar, 16, 1, .3f, 1f, 33)));
                    s.Add("marimba", Arp(new[] { "Dm", "Dm", "Bb", "A" }, Bar, 1, new[] { 0, 2, 1, 2, 0, 2, 1, 3 }, 4, 1, .5f));
                    s.Add("strings", Pad(new[] { "Dm", "Dm", "Bb", "A" }, Bar, 3, .5f));
                })
                .Section("A", 8, s =>
                {
                    s.Add("marimba", Arp(a, Bar, 1, new[] { 0, 2, 1, 2, 0, 2, 1, 3 }, 4, 1, .5f));
                    s.Add("pizz", Bass(a, Bar, "R.RR.R.RR.R.5.O.", 2));
                    s.Add("strings", Pad(a, Bar, 3, .45f));
                    var m = Melody(tuneA, 0, 2, .8f);
                    s.Add("flute", m);
                    if (s.Pass > 0) s.Add("clarinet", Octave(m, -1));
                    s.Add("horn", Comp(a, Bar, "X..X..X.........", 3, 2, .7f));
                    Drive(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("marimba", Arp(b, Bar, 1, new[] { 0, 1, 2, 1, 0, 2, 1, 3 }, 4, 1, .45f));
                    s.Add("pizz", Bass(b, Bar, "R.R.O.R.R.R.5.O.", 2));
                    s.Add("horn", Comp(b, Bar, "X.....X...X.....", 3, 4, .75f));
                    s.Add("strings", Pad(b, Bar, 4, .45f));
                    s.Add("glock", Melody(tuneB, 0, 2, .7f));
                    s.Add("flute", Melody(tuneB, 0, 2, .72f));
                    Drive(s);
                    s.Add("tom", Fill(s.LastBar + 8, 2, 50, 47, 45, 43));
                })
                .Section("C", 8, s =>
                {
                    s.Add("pizz", Bass(c, Bar, "R..R..R.R..R..R.", 2));
                    s.Add("timp", Repeat(Steps("X.....x.X.......", 38), Bar, 8));
                    s.Add("strings", Pad(c, Bar, 3, .55f));
                    string call = "D5:4 -:4 F5:2 E5:2 D5:4 | -:16 | C5:4 -:4 D5:2 C5:2 Bb4:4 | -:16";
                    string answer = "-:16 | A4:4 C5:4 E5:8 | -:16 | A4:4 C#5:4 E5:8";
                    s.Add("flute", Repeat(Melody(call, 0, 2, .75f), 4 * Bar, 2));
                    s.Add("clarinet", Repeat(Melody(answer, 0, 2, .75f), 4 * Bar, 2));
                    s.EveryBar("wood", "x..x..x...x..x..", 77);
                    s.EveryBar("kick", "X.......X.......");
                })
                .Section("turn", 4, s =>
                {
                    s.Add("strings", Pad(new[] { "A", "A", "A", "A7" }, Bar, 3, .6f));
                    s.Add("horn", Steps("X...............X...............X.......X.......", 57, 0, 4));
                    s.Add("timp", Roll(0, 64, 1, .2f, 1f, 33));
                    s.Add("tom", Fill(3 * Bar, 2, 52, 50, 47, 45, 43, 41, 40, 38));
                    s.Add("marimba", Repeat(Steps("xxxxxxxxxxxxxxxx", 69), Bar, 4));
                });
            song.Apply(t, "intro A A B C A B turn");
            return t;
        }
    }
}
