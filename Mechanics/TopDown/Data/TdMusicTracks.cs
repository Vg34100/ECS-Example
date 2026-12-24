using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicInstruments;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// THORNVALE's soundtrack (shared Mechanics/Audio/Music). Palette: adventure: harp, string pads and an airy choir,
    /// an ocarina lead, soft horns, upright bass, timpani and toms for danger and bosses.
    /// Rewritten 2026-12-24: arrangements of 1.5-2 minutes instead of 8-bar loops.
    /// <list type="bullet">
    /// <item>VALE (overworld, title): harp and ocarina, G major, 100 BPM. Stem "danger" (intensity .5-.8, rooms with
    /// enemies) brings in toms, timpani and string stabs.</item>
    /// <item>VILLAGE (towns, houses): a 3/4 folk dance on accordion, fiddle and guitar, D major, 108 BPM.</item>
    /// <item>DUNGEON: low drone, sparse harp, a distant ocarina, D minor with a flat second, 72 BPM.</item>
    /// <item>BOSS: timpani, horn and ocarina theme, E minor, 144 BPM; stem "rage" (second half of the fight) adds
    /// choir and racing strings.</item>
    /// <item>ENDING: the vale theme at half speed on harp and strings.</item>
    /// </list>
    /// </summary>
    public static class TdMusicTracks
    {
        public const string Vale = "td-vale", Dungeon = "td-dungeon", Boss = "td-boss", Ending = "td-ending";
        /// <summary>Added 2026-12-24: towns and houses (areas pick it through <c>TdAreaDef.Music</c>).</summary>
        public const string Village = "td-village";
        private const int Bar = 16;

        private static IReadOnlyList<MusicTrack> _all;
        public static IReadOnlyList<MusicTrack> All => _all ??= new[] { CreateVale(), CreateDungeon(), CreateBoss(), CreateEnding(), CreateVillage() };

        public static IReadOnlyList<MusicShowcaseRender> Showcase() => new[]
        {
            MusicShowcaseRender.Once("td-vale-calm.wav", All[0], .3f),
            MusicShowcaseRender.Once("td-vale-danger.wav", All[0], .8f),
            MusicShowcaseRender.Once("td-village.wav", All[4], .3f),
            MusicShowcaseRender.Once("td-dungeon.wav", All[1], .3f),
            MusicShowcaseRender.Once("td-boss.wav", All[2], 1f),
            MusicShowcaseRender.Once("td-ending.wav", All[3], 0f),
        };

        private static MusicLayer Ins(string name, SynthPatch patch, float gain, int stem = 0, float pan = 0f, float delay = 0f, float reverb = .3f) =>
            MusicLayer.Instrument(name, patch, gain, stem, pan, delay, reverb);

        private static MusicLayer Kit(string name, DrumSound sound, float gain, int stem = 0, float pan = 0f, float reverb = .2f) =>
            MusicLayer.Drums(name, sound, gain, stem, pan, reverb);

        private static MusicTrack Hall(string name, float bpm, float size = .7f, float mix = .26f) => new MusicTrack(name)
        {
            Bpm = bpm, DelayBeats = .75f, DelayFeedback = .3f, DelayMix = .3f, DelayTone = 2800f, TargetPeak = .82f,
            ReverbMix = mix, ReverbSize = size, ReverbDamp = .45f, ReverbPreDelay = .025f,
        };

        private static void TwoStems(MusicTrack track, string second, float from, float full)
        {
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem(second, from, full));
        }

        private const string ValeTune =
            "B4:4 D5:4 G5:8 | F#5:4 A5:4 D5:8 | E5:2 F#5:2 G5:4 B5:4 G5:4 | E5:8 C5:8 | " +
            "C5:4 E5:4 A5:6 G5:2 | F#5:4 D5:4 A4:8 | B4:2 C5:2 D5:4 G5:4 B5:4 | A5:12 -:4";

        // ------------------------------------------------------------------ VALE

        /// <summary>VALE: G major, 100 BPM, intro A B A C B outro = 48 bars (~115 s). Stem "danger" from intensity .5 to .8.</summary>
        public static MusicTrack CreateVale()
        {
            var t = Hall(Vale, 100f);
            t.TargetPeak = .93f;
            TwoStems(t, "danger", .5f, .8f);
            t.AddLayer(Ins("harp", Harp(), .3f, pan: -.2f, reverb: .35f));
            t.AddLayer(Ins("ocarina", Ocarina(), .4f, pan: .05f, delay: .15f, reverb: .35f));
            t.AddLayer(Ins("strings", StringPad(2000f), .12f, reverb: .45f));
            t.AddLayer(Ins("horn", Horn(), .3f, pan: .2f, reverb: .35f));
            t.AddLayer(Ins("bass", UprightBass(), .55f, reverb: .08f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .26f, pan: -.1f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .36f, reverb: 0f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .16f, 1, pan: .2f, reverb: .25f));
            t.AddLayer(Kit("timp", DrumSound.Timpani, .14f, 1, reverb: .3f));
            t.AddLayer(Ins("stabs", StringPad(2600f), .1f, 1, pan: -.15f, reverb: .25f));
            t.AddLayer(Ins("pizz", Pizzicato(), .22f, 1, pan: .3f));

            var a = new[] { "G", "D/F#", "Em", "C", "Am", "D", "G", "D" };
            var b = new[] { "C", "D", "Bm", "Em", "Am", "D", "G", "G" };
            var c = new[] { "Em", "C", "D", "Bm", "Em", "C", "Am", "B" };
            void Walk(MusicSection s)
            {
                s.EveryBar("kick", "X.......x.......");
                s.EveryBarWithFill("brush", "....x.......x...", "....x.......x.xx");
            }
            void Danger(MusicSection s, string[] chords)
            {
                s.EveryBarWithFill("tom", "x..x..x...x.x...", "x..x..x.x.x.xxxx", 45);
                s.Add("timp", Repeat(Steps("X...............", 43), Bar, s.Bars));
                s.Add("stabs", Comp(chords, Bar, "x..x..x.........", 4, 2, .6f));
                s.Add("pizz", Bass(chords, Bar, "R.R.R.R.R.R.R.R.", 3));
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    var c4 = new[] { "G", "C", "Em", "D" };
                    s.Add("harp", Humanize(Arp(c4, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .5f), .08f, 1));
                    s.Add("strings", Pad(c4, Bar, 3, .45f));
                    Danger(s, c4);
                })
                .Section("A", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(a, Bar, 2, new[] { 0, 1, 2, 1, 3, 2, 1, 2 }, 3, 3, .5f), .08f, 3 + s.Pass));
                    s.Add("strings", Pad(a, Bar, 3, .45f));
                    s.Add("bass", Bass(a, Bar, "R-----5-R---5---", 2));
                    var m = Melody(ValeTune, 0, 2, .76f);
                    s.Add("ocarina", s.Pass == 0 ? m : Vary(m, "G", MusicHarmony.Major, .2f, 7));
                    if (s.Pass > 0) s.Add("horn", Melody("G4:16 | F#4:16 | G4:16 | E4:16 | E4:16 | F#4:16 | G4:16 | F#4:16", 0, 2, .5f));
                    Walk(s);
                    Danger(s, a);
                })
                .Section("B", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(b, Bar, 4, new[] { 0, 2, 1, 3 }, 3, 4, .5f), .08f, 13));
                    s.Add("strings", Pad(b, Bar, 3, .5f));
                    s.Add("bass", Bass(b, Bar, "R-------5---3---", 2));
                    s.Add("horn", Melody("E5:4 G5:4 C6:8 | D6:6 C6:2 A5:8 | B5:4 F#5:4 D5:8 | E5:4 G5:4 B5:8 | C6:4 B5:4 A5:4 E5:4 | F#5:4 A5:4 D6:8 | B5:4 A5:4 G5:4 D5:4 | G5:12 -:4", 0, 2, .7f));
                    s.Add("ocarina", Melody("-:16 | -:8 E6:4 F#6:4 | -:16 | -:8 G6:4 B6:4 | -:16 | -:8 F#6:4 A6:4 | -:16 | -:16", 0, 2, .5f));
                    Walk(s);
                    Danger(s, b);
                })
                .Section("C", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(c, Bar, 2, new[] { 0, 1, 2, 3, 2, 1, 0, 1 }, 3, 2, .5f), .08f, 23));
                    s.Add("strings", Pad(c, Bar, 3, .55f));
                    s.Add("bass", Bass(c, Bar, "R-------R-------", 2));
                    s.Add("ocarina", Melody("E5:8 B4:8 | C5:8 E5:8 | D5:8 F#5:8 | B4:16 | E5:4 G5:4 B5:8 | C6:8 G5:8 | A5:4 C6:4 E6:8 | D#6:12 -:4", 0, 2, .72f));
                    s.EveryBar("kick", "X...............");
                    Danger(s, c);
                })
                .Section("outro", 4, s =>
                {
                    var c4 = new[] { "C", "D", "G", "G" };
                    s.Add("harp", c4.SelectMany((x, i) => Strum(x, i * Bar, 16, 3, 1, .5f)));
                    s.Add("strings", Pad(c4, Bar, 3, .45f));
                    s.Add("ocarina", Melody("E5:4 G5:4 C6:8 | A5:4 F#5:4 D5:8 | G5:16 | -:16", 0, 2, .6f));
                    Danger(s, c4);
                });
            song.Apply(t, "intro A B A C B outro");
            return t;
        }

        // ------------------------------------------------------------------ VILLAGE

        /// <summary>VILLAGE: D major waltz (3/4), 108 BPM, intro A A B A C B A = 60 bars (~100 s).</summary>
        public static MusicTrack CreateVillage()
        {
            const int B3 = 12;
            var t = Hall(Village, 108f, .5f, .2f);
            t.BeatsPerBar = 3;
            t.Swing = .06f;
            t.AddLayer(Ins("fiddle", Fiddle(), .26f, pan: -.1f, reverb: .3f));
            t.AddLayer(Ins("accordion", Accordion(), .22f, pan: .2f, reverb: .25f));
            t.AddLayer(Ins("guitar", NylonGuitar(), .26f, pan: -.3f, reverb: .2f));
            t.AddLayer(Ins("bass", UprightBass(), .38f, reverb: .05f));
            t.AddLayer(Ins("box", MusicBox(), .18f, pan: .35f, reverb: .35f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .36f, reverb: 0f));
            t.AddLayer(Kit("wood", DrumSound.Woodblock, .18f, pan: .4f));
            t.AddLayer(Kit("shaker", DrumSound.Shaker, .18f, pan: -.4f));

            var a = new[] { "D", "D", "G", "D", "D", "A", "A7", "D" };
            var b = new[] { "G", "G", "D", "D", "A", "A", "D", "D" };
            var c = new[] { "Bm", "Bm", "Em", "Em", "A", "A", "D", "F#7" };
            void OomPah(MusicSection s, string[] chords)
            {
                s.Add("bass", Bass(chords, B3, "R---5---5---", 2).Where(n => n.Step % B3 == 0).ToList());
                s.Add("guitar", Comp(chords, B3, "....x...x...", 3, 3, .5f));
                s.EveryBar("kick", "x...........");
                s.EveryBar("wood", "....x...x...", 76);
                s.EveryBar("shaker", "..x...x...x.");
            }

            var song = new MusicArrangement(B3)
                .Section("intro", 4, s =>
                {
                    OomPah(s, new[] { "D", "A", "D", "A7" });
                    s.Add("box", Melody("A5:4 F#5:4 D5:4 | E5:12 | F#5:4 A5:4 D6:4 | C#6:12", 0, 2, .5f));
                })
                .Section("A", 8, s =>
                {
                    OomPah(s, a);
                    var m = Melody("F#5:4 A5:4 D6:4 | C#6:2 D6:2 E6:4 D6:4 | B5:6 A5:2 G5:4 | F#5:8 -:4 | A5:4 F#5:4 D5:4 | E5:2 F#5:2 G5:4 B5:4 | A5:4 G5:4 E5:4 | D5:8 -:4", 0, 2, .76f);
                    if (s.Pass % 2 == 0) s.Add("fiddle", m);
                    else { s.Add("accordion", m); s.Add("fiddle", Octave(Velocity(m, .6f), -1)); }
                    if (s.Pass == 2) s.Add("box", Echo(m, 2, .4f, 12));
                })
                .Section("B", 8, s =>
                {
                    OomPah(s, b);
                    s.Add("accordion", Melody("B5:4 D6:4 B5:4 | G5:6 A5:2 B5:4 | A5:4 F#5:4 D5:4 | F#5:8 A5:4 | E5:4 C#5:4 E5:4 | A5:6 G5:2 E5:4 | F#5:4 E5:4 C#5:4 | D5:8 -:4", 0, 2, .76f));
                    s.Add("fiddle", Melody("G4:12 | B4:12 | A4:12 | D5:12 | C#5:12 | E5:12 | A4:12 | F#4:12", 0, 2, .45f));
                })
                .Section("C", 8, s =>
                {
                    OomPah(s, c);
                    s.Add("box", Melody("F#5:4 B5:4 D6:4 | C#6:8 B5:4 | G5:4 B5:4 E6:4 | D6:8 B5:4 | C#6:4 E6:4 A5:4 | G5:8 E5:4 | F#5:4 A5:4 D6:4 | C#6:8 A#5:4", 0, 2, .7f));
                    s.Add("fiddle", Melody("D5:12 | D5:12 | E5:12 | G5:12 | E5:12 | C#5:12 | D5:12 | C#5:12", 0, 2, .45f));
                });
            song.Apply(t, "intro A A B A C B A");
            return t;
        }

        // ------------------------------------------------------------------ DUNGEON

        /// <summary>DUNGEON: D minor (flat second), 72 BPM, A B A C = 32 bars (~107 s).</summary>
        public static MusicTrack CreateDungeon()
        {
            var t = Hall(Dungeon, 72f, .9f, .36f);
            t.DelayBeats = 1.5f; t.DelayFeedback = .45f; t.DelayMix = .4f; t.DelayTone = 1800f;
            t.TargetPeak = .74f;
            t.AddLayer(Ins("drone", StringPad(650f), .18f, reverb: .5f));
            t.AddLayer(Ins("choir", Choir(), .13f, reverb: .6f));
            t.AddLayer(Ins("harp", Harp(), .26f, pan: -.25f, delay: .3f, reverb: .5f));
            t.AddLayer(Ins("ocarina", Ocarina(), .26f, pan: .2f, delay: .3f, reverb: .6f));
            t.AddLayer(Ins("bass", SoftBass(), .28f, reverb: .15f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .3f, pan: .1f, reverb: .4f));
            t.AddLayer(Kit("timp", DrumSound.Timpani, .32f, reverb: .5f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .12f, pan: -.4f, reverb: .7f));

            var a = new[] { "Dm", "Dm", "Eb", "Dm", "Bb", "Gm", "Eb", "A" };
            var b = new[] { "Gm", "Gm", "Dm", "Dm", "Eb", "Eb", "A", "A" };
            var c = new[] { "Dm", "Eb", "Dm", "Eb", "Dm", "Eb", "Dm", "A" };
            void Heart(MusicSection s, float v) => s.Add("tom", Repeat(Steps("x..o............", 41).Select(n => new MusicNote(n.Step, 1, n.Pitch, n.Velocity * v)), Bar, s.Bars));

            var song = new MusicArrangement(Bar)
                .Section("A", 8, s =>
                {
                    s.Add("drone", Pad(a, Bar, 2, .5f));
                    s.Add("bass", Bass(a, Bar, "R---------------", 1));
                    s.Add("harp", Humanize(Arp(a, Bar, 4, new[] { 0, 2, 1, 4 }, 3, 4, .45f), .1f, 5 + s.Pass));
                    s.Add("ocarina", Melody("-:16 | A4:8 D5:8 | Eb5:8 D5:4 C5:4 | D5:16 | F5:8 D5:8 | Bb4:8 G4:8 | G4:4 Bb4:4 Eb5:8 | C#5:16", 0, 2, s.Pass == 0 ? .55f : .65f));
                    if (s.Pass > 0) s.Add("choir", Pad(a, Bar, 3, .35f));
                    Heart(s, .7f);
                    s.Add("chime", Steps("x", 74, 2 * Bar));
                })
                .Section("B", 8, s =>
                {
                    s.Add("drone", Pad(b, Bar, 2, .5f));
                    s.Add("choir", Pad(b, Bar, 3, .45f));
                    s.Add("bass", Bass(b, Bar, "R-------5-------", 1));
                    s.Add("harp", Melody("G4:4 Bb4:4 D5:8 | F5:8 D5:8 | A4:4 D5:4 F5:8 | E5:8 D5:8 | Eb5:4 G5:4 Bb5:8 | A5:8 G5:8 | E5:4 C#5:4 A4:8 | -:16", 0, 2, .66f));
                    Heart(s, .8f);
                    s.Add("timp", Roll(s.LastBar, 16, 1, .1f, .6f, 38));
                })
                .Section("C", 8, s =>
                {
                    s.Add("drone", Pad(c, Bar, 2, .55f));
                    s.Add("bass", Bass(c, Bar, "R-------R-------", 1));
                    Heart(s, 1f);
                    s.Add("timp", Repeat(Steps("x...............", 38), Bar * 2, 4).Concat(Roll(s.LastBar, 16, 1, .15f, .7f, 33)));
                    s.Add("ocarina", Melody("D6:16 | Eb6:16 | -:16 | -:16 | A5:16 | Bb5:16 | -:16 | C#6:16", 0, 2, .45f));
                    s.Add("chime", Steps("x...............................", 86).Concat(Steps("x", 87, 4 * Bar)));
                });
            song.Apply(t, "A B A C");
            return t;
        }

        // ------------------------------------------------------------------ BOSS

        /// <summary>BOSS: E minor, 144 BPM, intro A A B C A B turn = 56 bars (~93 s). Stem "rage" from intensity .7 to .9.</summary>
        public static MusicTrack CreateBoss()
        {
            var t = Hall(Boss, 144f, .55f, .18f);
            t.TargetPeak = .86f;
            TwoStems(t, "rage", .7f, .9f);
            t.AddLayer(Kit("timp", DrumSound.Timpani, .22f, reverb: .25f));
            t.AddLayer(Kit("tom", DrumSound.Tom, .32f, pan: .15f));
            t.AddLayer(Kit("kick", DrumSound.SoftKick, .55f, reverb: 0f));
            t.AddLayer(Kit("brush", DrumSound.Brush, .45f));
            t.AddLayer(Ins("pizz", Pizzicato(), .34f, pan: -.25f));
            t.AddLayer(Ins("bass", UprightBass(), .6f, reverb: .05f));
            t.AddLayer(Ins("horn", Horn(), .3f, pan: .1f, reverb: .3f));
            t.AddLayer(Ins("ocarina", Ocarina(), .4f, pan: -.05f, reverb: .3f));
            t.AddLayer(Ins("strings", StringPad(1800f), .12f, reverb: .35f));
            t.AddLayer(Ins("choir", Choir(), .16f, 1, reverb: .4f));
            t.AddLayer(Ins("run", Harp(), .22f, 1, pan: .3f, reverb: .25f));
            t.AddLayer(Kit("rim", DrumSound.Rim, .26f, 1, pan: -.2f));

            var a = new[] { "Em", "Em", "C", "D", "Em", "Em", "Am", "B" };
            var b = new[] { "C", "D", "Bm", "Em", "C", "D", "B", "B" };
            var c = new[] { "Am", "Em", "Am", "B", "Am", "Em", "Am", "B" };
            string theme = "B4:2 E5:2 G5:4 F#5:2 E5:2 B4:4 | C5:2 E5:2 A5:4 G5:2 F#5:2 E5:4 | E5:2 G5:2 C6:4 B5:2 A5:2 G5:4 | F#5:4 D5:4 A5:8 | " +
                           "B5:2 -:2 B5:2 C6:2 B5:2 A5:2 G5:4 | A5:2 -:2 A5:2 B5:2 A5:2 G5:2 F#5:4 | E5:2 F#5:2 G5:2 A5:2 C6:4 E6:4 | D#6:8 B5:8";
            void Fight(MusicSection s, string[] chords)
            {
                s.EveryBar("kick", "X.....x...X.....");
                s.EveryBarWithFill("brush", "....X.......X...", "....X.......XXXX");
                s.Add("timp", Repeat(Steps("X.......x.......", 40), Bar, s.Bars));
                s.Add("run", Arp(chords, Bar, 1, new[] { 0, 1, 2, 3, 2, 1, 0, 1 }, 4, 1, .45f));
                s.Add("choir", Pad(chords, Bar, 3, .5f));
                s.EveryBar("rim", "..x...x...x...x.");
            }

            var song = new MusicArrangement(Bar)
                .Section("intro", 4, s =>
                {
                    s.Add("timp", Repeat(Steps("X..x..X.", 40), 8, 6).Concat(Roll(3 * Bar, 16, 1, .3f, 1f, 35)));
                    s.Add("strings", Pad(new[] { "Em", "Em", "C", "B" }, Bar, 3, .5f));
                    s.Add("pizz", Repeat(Steps("x.x.x.x.x.x.x.x.", 52), Bar, 4));
                    s.Add("choir", Pad(new[] { "Em", "Em", "C", "B" }, Bar, 3, .4f));
                })
                .Section("A", 8, s =>
                {
                    s.Add("bass", Bass(a, Bar, "R.R.R.R.R.R.5.O.", 2));
                    s.Add("pizz", Arp(a, Bar, 2, new[] { 0, 1, 2, 1 }, 4, 1, .5f));
                    s.Add("strings", Pad(a, Bar, 3, .45f));
                    var m = Melody(theme, 0, 2, .82f);
                    s.Add("ocarina", Octave(m, 0));
                    if (s.Pass > 0) s.Add("horn", Octave(Velocity(m, .85f), -1));
                    else s.Add("horn", Comp(a, Bar, "X.....X.........", 3, 3, .7f));
                    Fight(s, a);
                })
                .Section("B", 8, s =>
                {
                    s.Add("bass", Bass(b, Bar, "R.R.O.R.R.R.5.O.", 2));
                    s.Add("pizz", Arp(b, Bar, 2, new[] { 0, 2, 1, 2 }, 4, 1, .45f));
                    s.Add("strings", Pad(b, Bar, 4, .5f));
                    s.Add("horn", Melody("G5:8 E5:8 | F#5:8 A5:8 | B5:4 A5:4 F#5:4 D5:4 | E5:16 | G5:4 A5:4 C6:8 | D6:4 C6:4 A5:8 | B5:4 D#6:4 F#6:8 | B5:16", 0, 2, .76f));
                    s.Add("ocarina", Melody("-:16 | -:8 A6:4 F#6:4 | -:16 | -:8 G6:4 E6:4 | -:16 | -:8 F#6:4 A6:4 | -:16 | -:16", 0, 2, .55f));
                    Fight(s, b);
                    s.Add("tom", Fill(s.LastBar + 8, 2, 52, 50, 47, 45));
                })
                .Section("C", 8, s =>
                {
                    s.Add("bass", Bass(c, Bar, "R..R..R.R..R..R.", 2));
                    s.Add("timp", Repeat(Steps("X.....x.X.......", 40), Bar, 8));
                    s.Add("strings", Pad(c, Bar, 3, .55f));
                    string call = "A5:4 -:4 C6:2 B5:2 A5:4 | E5:16 | A5:4 -:4 C6:2 D6:2 E6:4 | D#6:16";
                    s.Add("ocarina", Repeat(Melody(call, 0, 2, .78f), 4 * Bar, 2));
                    s.Add("tom", Repeat(Steps("................x.x.x...x.x.x...", 45), 2 * Bar, 4));
                    s.EveryBar("kick", "X.......X.......");
                    s.Add("choir", Pad(c, Bar, 3, .55f));
                })
                .Section("turn", 4, s =>
                {
                    s.Add("strings", Pad(new[] { "B", "B", "B", "B7" }, Bar, 3, .6f));
                    s.Add("horn", Steps("X...............X...............X.......X.......", 59, 0, 4));
                    s.Add("timp", Roll(0, 64, 1, .2f, 1f, 35));
                    s.Add("tom", Fill(3 * Bar, 2, 52, 50, 47, 45, 43, 41, 40, 38));
                    s.Add("choir", Pad(new[] { "B", "B", "B", "B7" }, Bar, 3, .6f));
                });
            song.Apply(t, "intro A A B C A B turn");
            return t;
        }

        // ------------------------------------------------------------------ ENDING

        /// <summary>ENDING: the vale theme at half speed, G major, 72 BPM, intro A A' B outro = 30 bars (~100 s).</summary>
        public static MusicTrack CreateEnding()
        {
            var t = Hall(Ending, 72f, .85f, .34f);
            t.TargetPeak = .78f;
            t.AddLayer(Ins("harp", Harp(), .3f, pan: -.2f, reverb: .45f));
            t.AddLayer(Ins("ocarina", Ocarina(), .32f, pan: .05f, delay: .2f, reverb: .45f));
            t.AddLayer(Ins("strings", StringPad(1800f), .15f, reverb: .5f));
            t.AddLayer(Ins("choir", Choir(), .12f, reverb: .6f));
            t.AddLayer(Ins("bass", SoftBass(), .24f, reverb: .1f));
            t.AddLayer(Ins("horn", Horn(), .16f, pan: .2f, reverb: .45f));
            t.AddLayer(Kit("chime", DrumSound.Chime, .14f, pan: .45f, reverb: .7f));

            var slow = Stretch(Melody(ValeTune, 0, 2, .7f), 2);
            var first = new[] { "G", "G", "D/F#", "D/F#", "Em", "Em", "C", "C" };
            var second = new[] { "Am", "Am", "D", "D", "G", "G", "D", "D" };
            var b = new[] { "C", "D", "Bm", "Em", "Am", "D", "G", "G" };
            var song = new MusicArrangement(Bar)
                .Section("intro", 2, s =>
                {
                    s.Add("harp", Strum("G", 0, 16, 3, 1).Concat(Strum("Cmaj7", Bar, 16, 3, 1)));
                    s.Add("strings", Pad(new[] { "G", "C" }, Bar, 3, .4f));
                    s.Add("chime", Steps("x", 79));
                })
                .Section("A1", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(first, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .45f), .08f, 2));
                    s.Add("strings", Pad(first, Bar, 3, .45f));
                    s.Add("bass", Bass(first, Bar, "R---------------", 2));
                    s.Add("ocarina", Slice(slow, 0, 8 * Bar));
                })
                .Section("A2", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(second, Bar, 2, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 3, 4, .45f), .08f, 3));
                    s.Add("strings", Pad(second, Bar, 3, .5f));
                    s.Add("choir", Pad(second, Bar, 3, .4f));
                    s.Add("bass", Bass(second, Bar, "R---------------", 2));
                    s.Add("ocarina", Slice(slow, 8 * Bar, 16 * Bar));
                    s.Add("horn", Melody("C4:32 | A3:32 | B3:32 | A3:32", 0, 2, .45f));
                })
                .Section("B", 8, s =>
                {
                    s.Add("harp", Humanize(Arp(b, Bar, 4, new[] { 0, 2, 1, 3 }, 3, 6, .45f), .08f, 4));
                    s.Add("strings", Pad(b, Bar, 3, .5f));
                    s.Add("bass", Bass(b, Bar, "R-------5-------", 2));
                    s.Add("horn", Melody("E5:4 G5:4 C6:8 | D6:6 C6:2 A5:8 | B5:4 F#5:4 D5:8 | E5:4 G5:4 B5:8 | C6:4 B5:4 A5:4 E5:4 | F#5:4 A5:4 D6:8 | B5:4 A5:4 G5:4 D5:4 | G5:12 -:4", 0, 2, .6f));
                    s.Add("chime", Steps("x", 83, 6 * Bar));
                })
                .Section("outro", 4, s =>
                {
                    var c4 = new[] { "C", "Cm", "G", "G" };
                    s.Add("harp", c4.SelectMany((x, i) => Strum(x, i * Bar, 16, 3, 2, .45f)));
                    s.Add("strings", Pad(c4, Bar, 3, .45f));
                    s.Add("ocarina", Melody("E5:8 G5:8 | Eb5:8 G5:8 | D5:16 | B4:16", 0, 2, .55f));
                });
            song.Apply(t, "intro A1 A2 B outro");
            return t;
        }
    }
}
