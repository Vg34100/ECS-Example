using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicInstruments;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// HIGHPINE's soundtrack (shared Mechanics/Audio/Music). Palette: nylon guitar and harp, flute, warm pads and an
    /// airy choir, upright bass, brushes and shaker, chimes and celesta, all in a big soft reverb.
    /// Rewritten 2026-12-24 (the user: "similar issues with music" as GARDEN CREW): one theme per kind of place, each an
    /// arrangement of sections that runs 1.5-2 minutes before repeating.
    /// <list type="bullet">
    /// <item>TRAIL (meadow, forest, village, orchard; the default): guitar and flute, G major, 96 BPM. Stem "walk"
    /// (intensity .3-.55) adds brushes, shaker and a harp counter line.</item>
    /// <item>COAST (shore, beaches, the Lantern Isle): a rolling 12/8 with harp and accordion, D mixolydian, 76 BPM;
    /// "walk" stem adds a soft frame-drum beat.</item>
    /// <item>HEIGHTS (high terrace, lake, snow col, gale ridge): open and airy, A lydian, celesta and choir, 84 BPM.</item>
    /// <item>NIGHT: a celesta lullaby with vibraphone, E-flat major, 66 BPM.</item>
    /// <item>CAVE (THE DEEP and every cave): drips in a cathedral reverb, low drone, D minor, 60 BPM.</item>
    /// <item>SUMMIT (ending/credits): everything together, F major rising to G, 100 BPM.</item>
    /// </list>
    /// </summary>
    public static class HikeMusic
    {
        public const string Trail = "hike-trail", Cave = "hike-cave", Summit = "hike-summit";
        /// <summary>Added 2026-12-24: the game still has to pick these (see the round-4 music report).</summary>
        public const string Coast = "hike-coast", Heights = "hike-heights", Night = "hike-night";
        private const int Bar = 16;

        private static IReadOnlyList<MusicTrack> _all;
        /// <summary>Trail, Cave, Summit first (HikeConfig's showcase indexes them), then Coast, Heights, Night.</summary>
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateTrail(), CreateCave(), CreateSummit(), CreateCoast(), CreateHeights(), CreateNight() };

        /// <summary>Outdoor track for a region and time of day (0..1, night before .23 and after .8).</summary>
        public static string ForRegion(string region, float timeOfDay)
        {
            if (timeOfDay < .23f || timeOfDay > .8f) return Night;
            return region switch
            {
                "SHORE" or "EAST BEACH" or "STRAIT" or "DRIFTWOOD COVE" or "GULL CLIFFS" or "WINDY HEATH" or "LIGHTHOUSE" => Coast,
                "HIGH TERRACE" or "LAKE" or "SNOW COL" or "GALE RIDGE" or "SUMMIT" => Heights,
                _ => Trail,
            };
        }

        public static IReadOnlyList<MusicShowcaseRender> Showcase() => new[]
        {
            MusicShowcaseRender.Once("highpine-trail.wav", All[0], .45f),
            MusicShowcaseRender.Once("highpine-coast.wav", All[3], .45f),
            MusicShowcaseRender.Once("highpine-heights.wav", All[4], .45f),
            MusicShowcaseRender.Once("highpine-night.wav", All[5], .3f),
            MusicShowcaseRender.Once("highpine-cave.wav", All[1], .4f),
            MusicShowcaseRender.Once("highpine-summit.wav", All[2], .6f),
        };

        private static MusicLayer Ins(string name, SynthPatch patch, float gain, int stem = 0, float pan = 0f, float delay = 0f, float reverb = .35f) =>
            MusicLayer.Instrument(name, patch, gain, stem, pan, delay, reverb);

        private static MusicLayer Kit(string name, DrumSound sound, float gain, int stem = 0, float pan = 0f, float reverb = .2f) =>
            MusicLayer.Drums(name, sound, gain, stem, pan, reverb);

        private static MusicTrack Hall(string name, float bpm, float size = .75f, float mix = .3f) => new MusicTrack(name)
        {
            Bpm = bpm, DelayBeats = .75f, DelayFeedback = .35f, DelayMix = .3f, DelayTone = 2600f, TargetPeak = .8f,
            ReverbMix = mix, ReverbSize = size, ReverbDamp = .45f, ReverbPreDelay = .03f,
        };

        private static void WalkStem(MusicTrack track)
        {
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("walk", .3f, .55f));
        }

        // ------------------------------------------------------------------ TRAIL

        /// <summary>TRAIL: G major, 96 BPM, intro A B A C A = 44 bars (~110 s).</summary>
        public static MusicTrack CreateTrail()
        {
            var t = Hall(Trail, 96f, .7f, .28f);
            t.Swing = .08f;
            WalkStem(t);
            t.AddLayer(Ins("guitar", NylonGuitar(), .34f, pan: -.2f, reverb: .3f));
            t.AddLayer(Ins("flute", Flute(), .32f, pan: .05f, delay: .15f, reverb: .4f));
            t.AddLayer(Ins("pad", WarmPad(1300f), .12f, reverb: .5f));
            t.AddLayer(Ins("bass", UprightBass(), .45f, reverb: .08f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .14f, pan: .4f, reverb: .6f));
            t.AddLayer(Ins("harp", Harp(), .3f, 1, pan: .3f, reverb: .4f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .4f, 1, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .32f, 1, pan: -.1f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .2f, 1, pan: .35f));

            var a = new[] { "G", "D/F#", "Em", "C", "G", "Bm", "C", "D" };
            var b = new[] { "C", "D", "Bm", "Em", "Am7", "D", "G", "G" };
            var c = new[] { "Em", "C", "G", "D", "Em", "C", "Am", "D" };
            string tune = "D5:4 G5:4 B5:6 A5:2 | A5:4 F#5:4 D5:8 | E5:2 F#5:2 G5:4 B5:4 E6:4 | D6:6 C6:2 G5:8 | " +
                          "B5:4 D6:4 B5:4 G5:4 | F#5:6 G5:2 A5:4 B5:4 | C6:4 B5:2 A5:2 G5:4 E5:4 | A5:12 -:4";
            void Walk(MusicSection s)
            {
                s.EveryBar("kick", "X.......x.......");
                s.EveryBarWithFill("brush", "....x.......x...", "....x.......x.xx");
                s.EveryBar("shaker", "x.x.x.x.x.x.x.x.");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c4 = new[] { "G", "C", "G", "D" };
                    s.Add("guitar", c4.SelectMany((ch, i) => Strum(ch, i * Bar, 16, 3, 1, .55f)));
                    s.Add("pad", Pad(c4, Bar, 3, .4f));
                    s.Add("flute", Melody("-:8 D6:1 E6:1 D6:6 | -:16 | -:8 B5:1 C6:1 B5:6 | -:16", 0, 2, .45f));
                    s.Add("chime", Steps("x", 79));
                })
                .Section("A", 8, s =>
                {
                    s.Add("guitar", Humanize(Arp(a, Bar, 2, new[] { 0, 2, 1, 2, 3, 2, 1, 2 }, 3, 3, .55f), .08f, 3 + s.Pass));
                    s.Add("bass", Bass(a, Bar, "R-----5-R-------", 2));
                    s.Add("pad", Pad(a, Bar, 3, .45f));
                    var m = Melody(tune, 0, 2, .74f);
                    s.Add("flute", s.Pass == 1 ? Vary(m, "G", MusicHarmony.Major, .2f, 4) : m);
                    if (s.Pass > 0) s.Add("harp", Echo(Slice(m, 0, 4 * Bar), 4 * Bar + 4, .55f, -12));
                    else s.Add("harp", Arp(a, Bar, 8, new[] { 4, 5 }, 4, 6, .5f));
                    Walk(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("guitar", b.SelectMany((ch, i) => Strum(ch, i * Bar, 6, 3, 1, .55f).Concat(Strum(ch, i * Bar + 6, 4, 3, 1, .4f, true)).Concat(Strum(ch, i * Bar + 10, 6, 3, 1, .45f))));
                    s.Add("bass", Bass(b, Bar, "R-------5---3---", 2));
                    s.Add("pad", Pad(b, Bar, 3, .5f));
                    s.Add("flute", Melody("E5:4 G5:4 C6:8 | D6:4 C6:2 B5:2 A5:8 | B5:4 A5:4 F#5:4 D5:4 | E5:12 -:4 | C6:4 B5:4 A5:4 G5:4 | F#5:4 A5:4 D6:8 | B5:4 G5:4 D5:4 G5:4 | G5:12 -:4", 0, 2, .76f));
                    s.Add("harp", Humanize(Arp(b, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 0, 1 }, 4, 2, .45f), .08f, 9));
                    Walk(s);
                    s.Add("chime", Steps("x", 83, s.LastBar));
                })
                .Section("C", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(c, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .55f), .08f, 21));
                    s.Add("pad", Pad(c, Bar, 3, .6f));
                    s.Add("bass", Bass(c, Bar, "R---------------", 2));
                    s.Add("guitar", Melody("B4:8 E5:8 | G5:8 E5:8 | D5:8 B4:8 | A4:16 | B4:8 E5:8 | G5:8 C6:8 | A5:8 E5:8 | F#5:16", 0, 2, .62f));
                    s.Add("flute", Melody("-:16 | -:16 | -:16 | D6:4 C6:4 A5:8 | -:16 | -:16 | -:16 | D6:4 E6:4 F#6:8", 0, 2, .5f));
                    s.EveryBar("shaker", "x.......x.......");
                });
            song.Apply(t, "intro A B A C A");
            return t;
        }

        // ------------------------------------------------------------------ COAST

        /// <summary>COAST: D mixolydian in 12/8, 76 BPM, intro A B bridge A = 34 bars (~107 s).</summary>
        public static MusicTrack CreateCoast()
        {
            const int B12 = 12;
            var t = Hall(Coast, 76f, .78f, .3f);
            t.StepsPerBeat = 3;
            WalkStem(t);
            t.AddLayer(Ins("harp", Harp(), .3f, pan: -.2f, reverb: .4f));
            t.AddLayer(Ins("accordion", Accordion(), .16f, pan: .2f, reverb: .35f));
            t.AddLayer(Ins("flute", Flute(), .32f, pan: .05f, delay: .2f, reverb: .45f));
            t.AddLayer(Ins("bass", UprightBass(), .45f, reverb: .1f));
            t.AddLayer(Ins("pad", Choir(), .12f, reverb: .55f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .14f, pan: .45f, reverb: .7f));
            t.AddLayer(Kit("drum", DrumSound.SoftKick, .42f, 1, reverb: .1f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .26f, 1, pan: .15f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .18f, 1, pan: -.35f));

            var a = new[] { "D", "C", "G", "D", "D", "C", "Em", "A" };
            var b = new[] { "G", "A", "F#m", "Bm", "G", "A", "D", "D" };
            var br = new[] { "Bm", "G", "D", "A", "Bm", "G", "Em", "A" };
            void Roll(MusicSection s)
            {
                s.EveryBar("drum", "X.....x.....", 60);
                s.EveryBar("brush", "..x..x..x..x");
                s.EveryBar("shaker", "x.xx.xx.xx.x");
            }

            var song = new MusicArrangement(B12)
                .Section("intro", 2, s =>
                {
                    s.Add("harp", Strum("D", 0, 12, 3, 1).Concat(Strum("C", B12, 12, 3, 1)));
                    s.Add("pad", Pad(new[] { "D", "C" }, B12, 3, .4f));
                    s.Add("chime", Steps("x", 81));
                })
                .Section("A", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(a, B12, 1, new[] { 0, 1, 2, 3, 2, 1 }, 3, 2, .5f, 3), .08f, 5 + s.Pass));
                    s.Add("bass", Bass(a, B12, "R-----5-----", 2));
                    s.Add("accordion", Pad(a, B12, 4, .45f));
                    var m = Melody("F#5:3 A5:3 D6:6 | E6:3 D6:2 C6:1 G5:6 | B5:3 A5:3 G5:3 B5:3 | A5:9 -:3 | " +
                                   "F#5:2 G5:1 A5:3 D6:3 F#6:3 | E6:6 C6:3 G5:3 | G5:3 F#5:3 E5:3 B4:3 | C#5:6 E5:3 A5:3", 0, 3, .76f);
                    s.Add("flute", s.Pass == 1 ? Vary(m, "D", MusicHarmony.Major, .2f, 8) : m);
                    Roll(s);
                })
                .Section("B", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(b, B12, 3, new[] { 0, 2, 1, 3 }, 3, 3, .5f, 3), .08f, 15));
                    s.Add("bass", Bass(b, B12, "R-----R--5--", 2));
                    s.Add("pad", Pad(b, B12, 3, .5f));
                    s.Add("accordion", Melody("B5:6 D6:6 | C#6:3 A5:3 E5:6 | F#5:3 A5:3 C#6:6 | B5:9 -:3 | G5:3 B5:3 D6:3 G6:3 | E6:6 C#6:6 | D6:3 A5:3 F#5:3 A5:3 | D5:9 -:3", 0, 3, .7f));
                    s.Add("flute", Melody("D5:12 | E5:12 | C#5:12 | D5:12 | B4:12 | C#5:12 | A4:12 | A4:12", 0, 3, .4f));
                    Roll(s);
                })
                .Section("bridge", 8, s =>
                {
                    s.Add("pad", Pad(br, B12, 3, .6f));
                    s.Add("bass", Bass(br, B12, "R-----------", 2));
                    s.Add("harp", Humanize(Arp(br, B12, 2, new[] { 0, 1, 2, 3, 4, 5 }, 3, 4, .5f, 3), .08f, 25));
                    s.Add("flute", Melody("F#5:12 | D5:6 B4:6 | A4:6 D5:6 | C#5:12 | F#5:6 A5:6 | B5:6 G5:6 | E5:6 G5:6 | A5:9 -:3", 0, 3, .6f));
                    s.Add("chime", Steps("x.......................x...........", 78));
                    s.EveryBar("drum", "X...........", 60);
                });
            song.Apply(t, "intro A B bridge A");
            return t;
        }

        // ------------------------------------------------------------------ HEIGHTS

        /// <summary>HEIGHTS: A lydian, 84 BPM, intro A B A C = 34 bars (~97 s). Airy: harp, celesta, choir, high flute.</summary>
        public static MusicTrack CreateHeights()
        {
            var t = Hall(Heights, 84f, .85f, .34f);
            t.AddLayer(Ins("harp", Harp(), .28f, pan: -.25f, reverb: .45f));
            t.AddLayer(Ins("celesta", Celesta(), .2f, pan: .3f, delay: .25f, reverb: .5f));
            t.AddLayer(Ins("flute", Flute(), .3f, pan: .05f, reverb: .5f));
            t.AddLayer(Ins("choir", Choir(), .16f, reverb: .6f));
            t.AddLayer(Ins("bass", SoftBass(), .24f, reverb: .1f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .15f, pan: .45f, reverb: .7f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .14f, pan: -.4f, reverb: .3f));

            var a = new[] { "A", "B/A", "C#m", "D", "A", "B/A", "F#m", "E" };
            var b = new[] { "D", "E", "C#m", "F#m", "D", "E", "A", "A" };
            var c = new[] { "F#m", "D", "A", "E", "F#m", "D", "A", "E" };
            var song = new MusicArrangement(Bar)
                .Section("intro", 2, s =>
                {
                    s.Add("choir", Pad(new[] { "A", "B/A" }, Bar, 3, .4f));
                    s.Add("celesta", Melody("E6:2 A6:2 B6:4 -:8 | D#6:2 F#6:2 B6:4 -:8", 0, 2, .5f));
                })
                .Section("A", 8, s =>
                {
                    s.Add("choir", Pad(a, Bar, 3, .5f));
                    s.Add("bass", Bass(a, Bar, "R-------5-------", 2));
                    s.Add("harp", Humanize(Arp(a, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .5f), .08f, 4 + s.Pass));
                    var m = Melody("E5:4 A5:4 C#6:8 | D#6:4 B5:4 F#5:8 | G#5:4 E5:4 C#5:8 | F#5:8 A5:8 | E6:4 C#6:4 A5:8 | B5:4 D#6:4 F#6:8 | E6:4 C#6:4 A5:4 F#5:4 | G#5:12 -:4", 0, 2, .72f);
                    s.Add("flute", m);
                    if (s.Pass > 0) s.Add("celesta", Echo(m, 2, .45f, 12));
                    s.EveryBar("shaker", "........x.......");
                })
                .Section("B", 8, s =>
                {
                    s.Add("choir", Pad(b, Bar, 3, .5f));
                    s.Add("bass", Bass(b, Bar, "R-------R-------", 2));
                    s.Add("harp", Humanize(Arp(b, Bar, 4, new[] { 0, 2, 1, 3 }, 3, 6, .5f), .08f, 14));
                    s.Add("celesta", Humanize(Melody("F#5:2 A5:2 D6:4 F#6:4 D6:4 | E6:4 B5:4 G#5:8 | C#6:4 E6:4 G#6:8 | F#6:8 C#6:8 | " +
                                                      "D6:2 F#6:2 A6:4 F#6:4 D6:4 | E6:4 G#6:4 B6:8 | A6:8 E6:8 | C#6:12 -:4", 0, 2, .7f), .06f, 2));
                    s.Add("flute", Melody("A4:16 | B4:16 | G#4:16 | A4:16 | A4:16 | B4:16 | C#5:16 | E5:16", 0, 2, .4f));
                    s.Add("chime", Steps("x", 81, s.LastBar));
                })
                .Section("C", 8, s =>
                {
                    s.Add("choir", Pad(c, Bar, 3, .6f));
                    s.Add("bass", Bass(c, Bar, "R---------------", 2));
                    s.Add("harp", c.SelectMany((ch, i) => Strum(ch, i * Bar, 16, 3, 2, .5f)));
                    s.Add("flute", Melody("C#5:16 | D5:16 | E5:16 | B4:16 | C#5:8 F#5:8 | A5:16 | E5:8 C#5:8 | B4:16", 0, 2, .6f));
                    s.Add("chime", Steps("x...............x...............", 76));
                });
            song.Apply(t, "intro A B A C");
            return t;
        }

        // ------------------------------------------------------------------ NIGHT

        /// <summary>NIGHT: E-flat major, 66 BPM, A B A C = 28 bars (~102 s). Celesta lullaby, vibes, crickets.</summary>
        public static MusicTrack CreateNight()
        {
            var t = Hall(Night, 66f, .8f, .34f);
            t.AddLayer(Ins("celesta", Celesta(), .26f, pan: .2f, delay: .25f, reverb: .5f));
            t.AddLayer(Ins("box", MusicBox(), .16f, pan: -.3f, reverb: .55f));
            t.AddLayer(Ins("vibes", Vibraphone(), .2f, pan: -.15f, reverb: .45f));
            t.AddLayer(Ins("pad", WarmPad(900f), .15f, reverb: .55f));
            t.AddLayer(Ins("bass", UprightBass(), .32f, reverb: .1f));
            t.AddLayer(Ins("flute", Flute(), .22f, pan: .1f, reverb: .5f));
            t.AddLayer(Kit("crickets", DrumSound.Shaker, .1f, pan: .5f, reverb: .3f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .12f, pan: -.45f, reverb: .7f));

            var a = new[] { "Ebmaj7", "Cm7", "Abmaj7", "Bb", "Ebmaj7", "Gm7", "Abmaj7", "Bbsus4" };
            var b = new[] { "Abmaj7", "Bb", "Gm7", "Cm7", "Fm7", "Bb", "Ebmaj7", "Ebmaj7" };
            var song = new MusicArrangement(Bar)
                .Section("A", 8, s =>
                {
                    s.Add("pad", Pad(a, Bar, 3, .5f));
                    s.Add("bass", Bass(a, Bar, "R-------........", 2));
                    s.Add("vibes", Comp(a, Bar, "........x.......", 4, 8, .4f));
                    var m = Melody("G5:4 Bb5:4 Eb6:6 D6:2 | C6:8 G5:8 | Ab5:4 C6:4 Eb6:4 G5:4 | F5:12 -:4 | G5:4 Bb5:4 Eb6:6 F6:2 | D6:8 Bb5:8 | C6:4 Ab5:4 Eb5:4 F5:4 | Bb4:12 -:4", 0, 2, .7f);
                    s.Add("celesta", m);
                    if (s.Pass > 0) { s.Add("box", Octave(Velocity(m, .7f), 1)); s.Add("flute", Melody("Eb5:16 | Eb5:16 | C5:16 | D5:16 | Eb5:16 | D5:16 | C5:16 | D5:16", 0, 2, .38f)); }
                    s.EveryBar("crickets", ".x.x....x.x.....");
                })
                .Section("B", 8, s =>
                {
                    s.Add("pad", Pad(b, Bar, 3, .5f));
                    s.Add("bass", Bass(b, Bar, "R-------5-------", 2));
                    s.Add("vibes", Humanize(Melody("C6:6 Bb5:2 Ab5:8 | D6:6 C6:2 Bb5:8 | Bb5:4 G5:4 D5:8 | Eb5:8 G5:8 | Ab5:4 C6:4 F6:8 | D6:8 Bb5:8 | G5:16 | -:16", 0, 2, .7f), .06f, 3));
                    s.Add("celesta", Arp(b, Bar, 4, new[] { 2, 3, 4, 3 }, 5, 4, .35f));
                    s.EveryBar("crickets", ".x.x....x.x.....");
                    s.Add("chime", Steps("x", 87, 6 * Bar));
                })
                .Section("C", 4, s =>
                {
                    var c = new[] { "Cm7", "Abmaj7", "Ebmaj7", "Bbsus4" };
                    s.Add("pad", Pad(c, Bar, 3, .55f));
                    s.Add("box", Melody("G6:4 Eb6:4 C6:8 | Ab5:16 | G5:4 Bb5:4 Eb6:8 | F6:16", 0, 2, .5f));
                    s.Add("chime", Steps("x...............................x", 82));
                });
            song.Apply(t, "A B A C");
            return t;
        }

        // ------------------------------------------------------------------ CAVE

        /// <summary>Water drips: pseudo-random high notes from a scale, sparse, deterministic.</summary>
        private static List<MusicNote> Drips(int bars, int seed, int[] pitches, float chance)
        {
            var notes = new List<MusicNote>();
            uint h = (uint)seed * 2654435761u;
            for (int step = 0; step < bars * Bar; step += 2)
            {
                h ^= h << 13; h ^= h >> 17; h ^= h << 5;
                if ((h & 0xFFFF) / 65536f >= chance) continue;
                notes.Add(new MusicNote(step, 2, pitches[(int)((h >> 16) % (uint)pitches.Length)], .35f + ((h >> 8) & 0xFF) / 255f * .4f));
            }
            return notes;
        }

        /// <summary>CAVE (THE DEEP): D minor, 60 BPM, A B A C = 28 bars (~112 s). Long cathedral reverb.</summary>
        public static MusicTrack CreateCave()
        {
            var t = Hall(Cave, 60f, .95f, .4f);
            t.ReverbDamp = .55f;
            t.DelayFeedback = .45f; t.DelayBeats = 1f; t.DelayMix = .35f; t.DelayTone = 1800f;
            t.TargetPeak = .72f;
            t.AddLayer(Ins("drone", StringPad(700f), .16f, reverb: .5f));
            t.AddLayer(Ins("choir", Choir(), .14f, reverb: .6f));
            t.AddLayer(Ins("drip", Kalimba(), .2f, pan: .35f, delay: .4f, reverb: .6f));
            t.AddLayer(Ins("glint", Glockenspiel(), .1f, pan: -.4f, delay: .3f, reverb: .7f));
            t.AddLayer(Ins("harp", Harp(), .24f, pan: -.2f, reverb: .5f));
            t.AddLayer(Ins("celesta", Celesta(), .2f, pan: .15f, reverb: .55f));
            t.AddLayer(Ins("bass", SoftBass(), .26f, reverb: .2f));
            t.AddLayer(Kit("timp", DrumSound.Timpani, .3f, reverb: .5f));

            int[] pent = { Note("D5"), Note("F5"), Note("G5"), Note("A5"), Note("C6"), Note("D6"), Note("F6") };
            var a = new[] { "Dm9", "Dm9", "Bbmaj7", "Bbmaj7", "Gm7", "Gm7", "Am7", "Am7" };
            var b = new[] { "Fmaj7", "C", "Dm9", "Am7", "Bbmaj7", "F", "Gm7", "Asus4" };
            var song = new MusicArrangement(Bar)
                .Section("A", 8, s =>
                {
                    s.Add("drone", Pad(a, Bar, 2, .5f));
                    s.Add("bass", Bass(a, Bar, "R---------------", 1));
                    s.Add("drip", Drips(8, 11 + s.Pass, pent, .16f));
                    s.Add("glint", Drips(8, 31 + s.Pass, pent.Select(p => p + 12).ToArray(), .05f));
                    s.Add("choir", Melody("A4:16 | F4:16 | D5:16 | C5:8 A4:8 | Bb4:16 | D5:16 | C5:16 | E5:16", 0, 2, s.Pass == 0 ? .5f : .6f));
                    if (s.Pass > 0) s.Add("harp", Arp(a, Bar, 4, new[] { 0, 2, 4, 2 }, 3, 4, .4f));
                    s.Add("timp", Roll(s.LastBar, 16, 1, .1f, .45f, 38));
                })
                .Section("B", 8, s =>
                {
                    s.Add("drone", Pad(b, Bar, 2, .5f));
                    s.Add("choir", Pad(b, Bar, 3, .4f));
                    s.Add("bass", Bass(b, Bar, "R-------5-------", 1));
                    s.Add("harp", Humanize(Arp(b, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 0, 1 }, 3, 3, .45f), .08f, 7));
                    s.Add("celesta", Melody("A5:8 C6:8 | G5:16 | F5:8 E5:8 | C5:16 | D5:8 F5:8 | A5:16 | G5:8 Bb5:8 | A5:16", 0, 2, .62f));
                    s.Add("drip", Drips(8, 51, pent, .08f));
                })
                .Section("C", 4, s =>
                {
                    var c = new[] { "Dm9", "Dm9", "Bbmaj7", "A" };
                    s.Add("drone", Pad(c, Bar, 2, .6f));
                    s.Add("bass", Bass(c, Bar, "R---------------", 1));
                    s.Add("timp", Roll(Bar, 48, 2, .1f, .6f, 38));
                    s.Add("glint", Melody("-:16 | D7:4 A6:4 F6:8 | -:16 | C#7:16", 0, 2, .4f));
                });
            song.Apply(t, "A B A C");
            return t;
        }

        // ------------------------------------------------------------------ SUMMIT

        /// <summary>SUMMIT (ending): F major, 100 BPM, intro A B A A(up a tone) outro = 40 bars (~96 s).</summary>
        public static MusicTrack CreateSummit()
        {
            var t = Hall(Summit, 100f, .8f, .3f);
            t.TargetPeak = .84f;
            t.AddLayer(Ins("guitar", NylonGuitar(), .3f, pan: -.25f, reverb: .3f));
            t.AddLayer(Ins("harp", Harp(), .24f, pan: .3f, reverb: .4f));
            t.AddLayer(Ins("flute", Flute(), .32f, pan: .05f, reverb: .4f));
            t.AddLayer(Ins("horn", Horn(), .2f, pan: -.1f, reverb: .4f));
            t.AddLayer(Ins("choir", Choir(), .14f, reverb: .55f));
            t.AddLayer(Ins("bass", UprightBass(), .45f, reverb: .08f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .42f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .32f));
            t.AddLayer(Kit("timp", DrumSound.Timpani, .36f, reverb: .4f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .16f, pan: .45f, reverb: .7f));

            var a = new[] { "F", "C/E", "Dm", "Bb", "F", "Am", "Bb", "C" };
            var b = new[] { "Bb", "C", "Am", "Dm", "Gm7", "C", "F", "F" };
            string tune = "C5:4 F5:4 A5:6 G5:2 | G5:4 E5:4 C5:8 | D5:2 E5:2 F5:4 A5:4 D6:4 | C6:6 Bb5:2 F5:8 | " +
                          "A5:4 C6:4 F6:6 E6:2 | E6:4 C6:4 A5:8 | Bb5:2 A5:2 G5:4 F5:4 D5:4 | E5:12 -:4";
            void Full(MusicSection s, string[] ch, int up)
            {
                var c = ch;
                s.Add("guitar", Transpose(c.SelectMany((x, i) => Strum(x, i * Bar, 8, 3, 1, .55f).Concat(Strum(x, i * Bar + 8, 8, 3, 1, .45f, true))), up));
                s.Add("harp", Transpose(Humanize(Arp(c, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 2, 3 }, 4, 2, .45f), .08f, 5 + up), up));
                s.Add("bass", Transpose(Bass(c, Bar, "R-----5-R---3---", 2), up));
                s.Add("choir", Transpose(Pad(c, Bar, 3, .5f), up));
                s.EveryBar("kick", "X.......x.......");
                s.EveryBarWithFill("brush", "....x.......x...", "....x.......xxxx");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c = new[] { "F", "Bb", "F", "C" };
                    s.Add("harp", Humanize(Arp(c, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .5f), .08f, 1));
                    s.Add("choir", Pad(c, Bar, 3, .45f));
                    s.Add("timp", Roll(3 * Bar, 16, 1, .15f, .8f, 41));
                    s.Add("chime", Steps("x", 77));
                })
                .Section("A", 8, s =>
                {
                    Full(s, a, 0);
                    var m = Melody(tune, 0, 2, .76f);
                    s.Add("flute", m);
                    if (s.Pass > 0) s.Add("horn", Octave(Velocity(m, .85f), -1));
                    s.Add("timp", Steps("X", 41).Concat(Steps("x", 41, 4 * Bar)));
                })
                .Section("B", 8, s =>
                {
                    Full(s, b, 0);
                    s.Add("flute", Melody("D6:4 C6:4 Bb5:8 | C6:4 Bb5:4 G5:8 | A5:4 C6:4 E6:4 C6:4 | D6:8 A5:8 | Bb5:4 D6:4 G6:8 | E6:4 C6:4 G5:8 | A5:4 C6:4 F6:8 | F6:12 -:4", 0, 2, .78f));
                    s.Add("horn", Melody("F4:16 | G4:16 | E4:16 | F4:16 | D4:16 | E4:16 | F4:16 | C4:16", 0, 2, .55f));
                    s.Add("timp", Roll(s.LastBar, 16, 1, .2f, .9f, 41));
                })
                .Section("up", 8, s =>
                {
                    Full(s, a, 2);
                    var m = Transpose(Melody(tune, 0, 2, .8f), 2);
                    s.Add("flute", m);
                    s.Add("horn", Octave(Velocity(m, .85f), -1));
                    s.Add("timp", Steps("X", 43).Concat(Steps("X", 43, 4 * Bar)));
                    s.Add("chime", Steps("x", 86));
                })
                .Section("outro", 4, s =>
                {
                    var c = new[] { "G", "D", "C", "C" };
                    s.Add("harp", c.SelectMany((x, i) => Strum(x, i * Bar, 16, 4, 1, .5f)));
                    s.Add("choir", Pad(c, Bar, 3, .5f));
                    s.Add("flute", Melody("B5:4 D6:4 G6:8 | F#6:16 | E6:4 D6:4 C6:8 | G5:16", 0, 2, .6f));
                    s.Add("bass", Bass(c, Bar, "R---------------", 2));
                    s.Add("chime", Steps("x", 79, 3 * Bar));
                });
            song.Apply(t, "intro A B A up outro");
            return t;
        }
    }
}
