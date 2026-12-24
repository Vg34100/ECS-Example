using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// Round 4 direction pitches: separate prototype areas, never saved, reached by the pitch:name scenario key or the
    /// PITCHES row on the title screen (DevMode). Logic in TopDown/Pitches.
    /// THE LAST LAMPLIGHTER: MERRYWICK (open 60x30, written restored; the faded vale is the other layer: fog walls '-',
    /// the orchard bridge erased, hush creatures) and THE LAMP HOUSE (5 rooms, boss THE HUSH WARDEN).
    /// CHANGELING: HOLLIN (open 40x20: the meadow, the walled village, the beacon on the pond islet).
    /// THE WALKING TOWN: the beast's back (open 40x20 oval, void around it) and the ground below at the first stop.
    /// </summary>
    public static partial class TdWorld
    {
        public const string LampVale = "p-lamp", LampHouse = "p-lamphouse", ChangeVale = "p-change", TownBack = "p-town", TownScout = "p-scout";
        public const string BossWarden = "warden";
        public const string AnselId = "ansel", MollId = "moll", TamsinId = "tamsin", ReeveId = "reeve", DillyId = "dilly", GranId = "gran",
            MotherId = "mossling", HobId = "hob", KitId = "kit", VeyId = "vey";

        /// <summary>MERRYWICK's lamp (global tile) and the lamp house door.</summary>
        public static readonly Point LampSpot = new Point(30, 14), LampHouseDoor = new Point(51, 7);
        /// <summary>HOLLIN's beacon and the plank bridge laid to the islet once it burns (global tiles, row 7).</summary>
        public static readonly Point BeaconSpot = new Point(29, 4);
        /// <summary>The beast's back: where the rope ladder hangs when it stops; the ground below: the ladder's foot.</summary>
        public static readonly Point TownLadder = new Point(20, 18), ScoutLadder = new Point(20, 6);

        private static TdAreaDef BuildLampVale()
        {
            var map = new TdOpenMap { Rows = LampRestored };
            map.Regions.Add(new TdRegion("MERRYWICK", new Rectangle(0, 0, 60, 30), new Color(104, 162, 80)));
            map.Npcs[new Point(16, 14)] = AnselId;
            map.Npcs[new Point(38, 13)] = MollId;
            map.Npcs[new Point(23, 16)] = TamsinId;
            map.Chests[new Point(27, 4)] = "memory:musicbox";
            map.Chests[new Point(6, 13)] = "memory:ribbon";
            map.Chests[new Point(52, 20)] = "piece";
            map.Signs[new Point(49, 8)] = "THE LAMP HOUSE. Keep the {erase}first flame{/} burning.";
            map.Signs[new Point(28, 17)] = "{erase}MERRYWICK{/}. The lamp that never goes out.";
            map.Warps[new Point(51, 6)] = new TdWarp(LampHouse, new Point(9, 28));
            var area = TdAreaDef.FromOpenMap(LampVale, "MERRYWICK", TdTheme.Vale, TdMusicTracks.Village, map);
            area.Prototype = true;
            TdAreaDef.SetOtherLayer(area, LampFaded);
            return area;
        }

        private static TdAreaDef BuildLampHouse()
        {
            var a = new TdAreaDef { Id = LampHouse, Name = "THE LAMP HOUSE", Theme = TdTheme.Lamp, RoomsW = 2, RoomsH = 3, Dungeon = LampHouse, Music = TdMusicTracks.Dungeon, BossKind = BossWarden, Prototype = true };
            var r10 = a.Room(1, 0,
                "####################",
                "#..*............*..#",
                "#..................#",
                "#..................#",
                "S.........Z........#",
                "S..................#",
                "#..................#",
                "#..*............*..#",
                "#..................#",
                "####################").Named("THE LAMP ROOM");
            var r00 = a.Room(0, 0,
                "####################",
                "#.........#........#",
                "#..g......#........#",
                "#.........#..x.....#",
                "#.........#.......S.",
                "#.................S.",
                "#.........#........#",
                "#..k...............#",
                "#..............s...#",
                "#########..#########").Named("THE GALLERY");
            var r01 = a.Room(0, 1,
                "#########DD#########",
                "#...............f..#",
                "#..****....****....#",
                "#..................#",
                "#........f..........",
                "#...................",
                "#..****....****....#",
                "#.................C#",
                "#..................#",
                "########....########").Named("THE DARK STAIR");
            var r11 = a.Room(1, 1,
                "####################",
                "#..................#",
                "#..m...........m...#",
                "#.......####.......#",
                "S.......####.......#",
                "S.........g........#",
                "#..................#",
                "#..m...............#",
                "#..................#",
                "####################").Named("THE WICK ROOM");
            var r02 = a.Room(0, 2,
                "########....########",
                "########....########",
                "#.................s#",
                "#...m..............#",
                "#..........m.......#",
                "#..................#",
                "#.......*....*.....#",
                "#..................#",
                "#........@.........#",
                "#########>##########").Named("THE LOWER HALL");
            r02.Sign("The lamp house kept the first flame. Something sits with it now.").Warp(LampVale, 2, 0, 11, 7);
            r01.Chest("memory:oil");
            r11.Clear("key");
            r00.Sign("A switch on the far side. Swords reach.");
            r10.AfterBossTo(10, 1, LampVale, LampHouseDoor);
            return a;
        }

        private static TdAreaDef BuildChangeVale()
        {
            var map = new TdOpenMap { Rows = ChangelingRows };
            map.Regions.Add(new TdRegion("HOLLIN", new Rectangle(0, 0, 40, 20), new Color(110, 160, 90)));
            map.Npcs[new Point(4, 6)] = GranId;
            map.Npcs[new Point(12, 8)] = ReeveId;
            map.Npcs[new Point(19, 12)] = DillyId;
            map.Npcs[new Point(35, 15)] = MotherId;
            map.Signs[new Point(22, 8)] = "The beacon on the islet keeps the night off Hollin. Nobody has reached it since the stepping stones sank.";
            map.Signs[new Point(17, 16)] = "Mind the ditch. Mosslings get in through it.";
            var area = TdAreaDef.FromOpenMap(ChangeVale, "HOLLIN", TdTheme.Vale, TdMusicTracks.Village, map);
            area.Prototype = true;
            return area;
        }

        private static TdAreaDef BuildTownBack()
        {
            var map = new TdOpenMap { Rows = TownRows };
            map.Regions.Add(new TdRegion("THE WALKING TOWN", new Rectangle(0, 0, 40, 20), new Color(150, 120, 90)));
            map.Npcs[new Point(34, 9)] = HobId;
            map.Npcs[new Point(18, 10)] = KitId;
            map.Npcs[new Point(23, 14)] = VeyId;
            map.Signs[new Point(6, 8)] = "TOWN RULE ONE: no running on the shell when she turns.";
            var area = TdAreaDef.FromOpenMap(TownBack, "THE WALKING TOWN", TdTheme.Beast, TdMusicTracks.Village, map);
            area.Prototype = true;
            return area;
        }

        private static TdAreaDef BuildTownScout()
        {
            var map = new TdOpenMap { Rows = ScoutRows };
            map.Regions.Add(new TdRegion("THE SPLIT", new Rectangle(0, 0, 40, 20), new Color(150, 160, 100)));
            map.Npcs[new Point(25, 11)] = VeyId;
            map.Signs[new Point(20, 11)] = "OLD LAND BRIDGE. Went down in the spring flood.";
            map.Warps[ScoutLadder] = new TdWarp(TownBack, new Point(20, 17));
            var area = TdAreaDef.FromOpenMap(TownScout, "THE SPLIT", TdTheme.Vale, TdMusicTracks.Vale, map);
            area.Prototype = true;
            return area;
        }

        private static readonly string[] LampRestored =
        {
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TT......,......T......................T........#########..TT",
            "TT....,........T..F...........F..F....T,,......#########..TT",
            "TT.,,,,........T..........FC..........T........#########..TT",
            "TT....,......,.T......F...............T........#########..TT",
            "TT.....,.......T....F.............F...T........####>####..TT",
            "TT.....,.......T......................T.....::::::::......TT",
            "TT.,.,,........TTTTTT:::TTTTRRRRRTTTTTT...,.:....s.......,TT",
            "TT....,..,.,..........:.....RRRRR...RRRRRR..:......,....T.TT",
            "TT....T......RRRRRR...:.....HHHHH...RRRRRR..:.............TT",
            "TT...T.T.....RRRRRR...:..,..HHHHH...HHHHHH..:...T..,......TT",
            "TT.......T...HHHHHH...::::::::::::::HHHHHH..:.......,T....TT",
            "TT..T.C.,....HHHHHH......:::::::::::,.N.,...:.............TT",
            "TT..............N,.......:::::L::::::::::::::,............TT",
            "TT........,,........,....:::::::::::......................TT",
            "TT...,................,N.:::::::::::...,.~~TTTTTTTTTTTTTTTTT",
            "TT,.....,,....T,..,T.....:::s:::::::.....~~...............TT",
            "TT..........,........,...:::::::::::.....~~...T...T...T...TT",
            "TT.....,...,.........,....:..............~~..,.......,,..,TT",
            "TT....,,:::::::::::::::::::......,...,,,.~~.........C.,,..TT",
            "TT...,..:...,.......,...,,...............~~...............TT",
            "TT......:.~~~~.......,.....,.............==:::::......T...TT",
            "TT..,...:.~~~~..........T.,...~~~~~~..,..~~...,.......,..,TT",
            "TT......:.~~~~....T,,..,......~~~~~~.,...~~.....,.T....,..TT",
            "TT......:.,............,......~~~~~~..T..~~..,............TT",
            "TT....,.@...,.......T........,...........~~.....T....T...,TT",
            "TT......:........,.......................~~...............TT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
        };
        private static readonly string[] LampFaded =
        {
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TT------,......T......................T........#########..TT",
            "TT------.......T......................T,,......#########..TT",
            "TT------.......T...........C..........T........#########..TT",
            "TT------.....,.T......................T........#########..TT",
            "TT.....,..----.T......................T........####>####..TT",
            "TT.....,..----.T......................T.....::::::::......TT",
            "TT.,.,,f.......TTTTTT---TTTT-----TTTTTT...,.:....s.......,TT",
            "TT....,..,.,..........:.....RRRRR...RRRRRR..:--....,....T.TT",
            "TT....T......RRRRRR...:.....HHHHH...RRRRRR..:-f...........TT",
            "TT...T.T.....RRRRRR...:..,..HHHHH...HHHHHH..:...T..,......TT",
            "TT.......T...HHHHHH...::::::::::::::HHHHHH..:.......,T....TT",
            "TT..T.C.,....HHHHHH......:::::::::::,.N.,...:...m.........TT",
            "TT..............N,.......:::::L::::::::::::::,............TT",
            "TT........m,........,....:::::::::::......................TT",
            "TT---m................,N.:::::::::::..m,.~~TTTTTTTTTTTTTTTTT",
            "TT---...,,....T,..,T.....:::s:::::::.....~~...............TT",
            "TT---.......,........,...:::::::::::.....~~...T...T...T...TT",
            "TT.....,...,.........,....:..............~~..,.......,,..,TT",
            "TT....,,:::::::::::::::::::......,...,,,.~~.........C.,,..TT",
            "TT...,..:...,.......,...,,...............~~...............TT",
            "TT......:.~~~~......f,.....,......m......~~:::::......T...TT",
            "TT..,...:.~~~~..........T.,...~~~~~~..,..~~...,.......,..,TT",
            "TT......:.~~~~....T,,..,......~~~~~~.,...~~.....,.T.-----.TT",
            "TT......:.,.m..........,......~~~~~~..T..~~..,......-----.TT",
            "TT....,.@...,.......T........,----------.~~.....T...-T---,TT",
            "TT......:........,............----------.~~...............TT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
        };
        private static readonly string[] ChangelingRows =
        {
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "T.............##....,.,.........,RRRR..T",
            "T.RRRRR,,..,..##.RRRRR...........RRRR.,T",
            "T,RRRRR..T....##.RRRRR.,~~~~~~~~~HHHH..T",
            "T.HHHHH.......##.HHHHH..~~~~.y.~~HHHH,.T",
            "T.HHHHH.......##.HHHHH..~~~~...~~.....,T",
            "T...N.........##..,.....~~.~..w~~......T",
            "T..,..........##........~~~~...~~......T",
            "T...........N.##......s.~~~~~~~~~,....,T",
            "T.............I........,~~~~~~~~~,..,..T",
            "T.@,..........I............,,..........T",
            "T..,,.........##...........,..........,T",
            "T.,....m.,....##...N.,...,....,........T",
            "T.,,.....,.T..##..................,....T",
            "T...m.........~~....,....,..,......,T..T",
            "T........m....~~.........,,......T.N.T.T",
            "T,...,...,T...~~.s,................T,..T",
            "T..T..........##.,.........,.....T...T.T",
            "T......,......##,,..,,.........,.......T",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
        };
        private static readonly string[] TownRows =
        {
            "!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!",
            "!!!!!!!!!!!!!UUUUUUUUUUUUUU!!!!!!!!!!!!!",
            "!!!!!!!!!UUUU..............UUUU!!!!!!!!!",
            "!!!!!!UUU......RRRRRR..........UUU!!!!!!",
            "!!!!!U..RRRRR..RRRRRR...RRRRR.....U!!!!!",
            "!!!UU...RRRRR..HHHHHH...RRRRR......UU!!!",
            "!!U.....HHHHH..HHHHHH...HHHHH........U!!",
            "!!U.....HHHHH...........HHHHH........U!!",
            "!U....s...............................U!",
            "!U............l.......l.......l...N...U!",
            "!U.....l..........N.@.................U!",
            "!U....................................U!",
            "!!U.......RRRR.............RRRRR.....U!!",
            "!!U.......RRRR.............RRRRR.....U!!",
            "!!!UU.....HHHH.........N...HHHHH...UU!!!",
            "!!!!!U....HHHH......l......HHHHH..U!!!!!",
            "!!!!!!UUU......................UUU!!!!!!",
            "!!!!!!!!!UUUU..............UUUU!!!!!!!!!",
            "!!!!!!!!!!!!!UUUUUUUUUUUUUU!!!!!!!!!!!!!",
            "!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!",
        };
        private static readonly string[] ScoutRows =
        {
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!T",
            "T...................>..................T",
            "T........,..,...,,..@.............,...,T",
            "T...T.......,,...,....,.........T..,...T",
            "T...,,.....,..,...,..,...,...,.........T",
            "T,....,.T............,........,,.......T",
            "T.T........,........s,,.,N..........T..T",
            "T.......,.......##..,..##..,...........T",
            "^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^",
            "^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^",
            "^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^",
            "................##.....##...............",
            "TTTTTTTTTTTTTTTTTT:::::TTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT",
        };
    }
}
