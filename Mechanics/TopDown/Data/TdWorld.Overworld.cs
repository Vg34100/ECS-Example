namespace ECS_Base.Mechanics.TopDown.Data
{
    public static partial class TdWorld
    {
        public const string ElderId = "elder", FisherId = "fisher", ScoutId = "scout", ShopkeeperId = "shopkeeper", HermitId = "hermit";

        /// <summary>
        /// THE VALE, 5x5 screens. Routes: the village (2,2) and the start (2,3) in the middle; the ROOTCELLAR gate east
        /// (4,2); the river bridge (1,1) blocked by brittle rock (DASH BOOTS) leads to the marsh and the MIRE TEMPLE gate
        /// (0,0), whose door is cracked stone (BLAST SEEDS); the shrine island (2,0) needs the VINE HOOK.
        /// Secrets: cracked cliff cave (3,1), the hermit behind brittle rock (4,0), the glade islet (1,3), stairs under a
        /// bush in the south ruins (3,4).
        /// </summary>
        private static TdAreaDef BuildOverworld()
        {
            var a = new TdAreaDef { Id = Overworld, Name = "THE VALE", Theme = TdTheme.Vale, RoomsW = 5, RoomsH = 5, Music = TdMusicTracks.Vale };

            a.Room(0, 0,
                "TTTTTTTTTTTTTTTTTTTT",
                "T~~~~##########~~~TT",
                "T~~..#........#..~~T",
                "T~...#...>....#.....",
                "T,...####%#####.....",
                "T,,,......m.........",
                "T~~....,,......,.m..",
                "T~~~..m.....~~~....T",
                "TT~~~~~~,,~~~~~~~TTT",
                "TTTTTTTTTTTTTTTTTTTT").Named("MIRE GATE").Warp(Mire, 1, 2, 9, 7);

            a.Room(1, 0,
                "TTTTTTTTTTTTTTTTTTTT",
                "T~~~,,....~~~~,,~~TT",
                "T~,,.....f.....,,.~T",
                "....~~.......~~...~T",
                "......,,...m.....,,T",
                ".....~~~..,,...f...T",
                "...,,..~~.....~~...T",
                "T~~...,,......~~~..T",
                "T~~~~,,.........~~TT",
                "TTTTTTTT....TTTTTTTT").Named("THE MARSH");

            a.Room(2, 0,
                "TTTTTTTTTTTTTTTTTTTT",
                "T~~~~~~******~~~~~~T",
                "T~~~~~~*..W.*~~~~~~T",
                "T~~~~~~*.P..*~~~~~~T",
                "T~~~~~~*....*~~~~~~T",
                "T~~~~~~~~~~~~~~~~~~T",
                "T~~~~~~~~~~~~~~~~~~T",
                "T..F............F..T",
                "TT.F.....P......F.TT",
                "TTTTTTTT....TTTTTTTT").Named("LAKE SHRINE");

            a.Room(3, 0,
                "####################",
                "#...##########...###",
                "#.....,,......f....#",
                "#..##.....##........",
                "#..##..m..##........",
                "#......,,...........",
                "#...f...........m...",
                "##.......,,........#",
                "###...............##",
                "########....########").Named("HIGH CLIFFS");

            a.Room(4, 0,
                "####################",
                "####.>.#############",
                "####BBB#####.....TT#",
                "..........,,......T#",
                "........m.........T#",
                "...,,.........,,..T#",
                "......f.......m...T#",
                "#TT.....,,........T#",
                "#TTT..............T#",
                "########....########").Named("HERMIT'S LEDGE").Warp("hermit", 0, 0, 9, 7);

            a.Room(0, 1,
                "TTTTTTTTTTTTTTTTTTTT",
                "T~~~TTTT~~~~TTT~~~TT",
                "T~~,,...~~.....,,.~T",
                "T.,,..m...,,......o.",
                "T......TT.....m.....",
                "T..o...TT...,,......",
                "T...,,......o.......",
                "T..m.....,,......TTT",
                "TTT...............TT",
                "TTTTTTTT....TTTTTTTT").Named("WEST MARSH");

            a.Room(1, 1,
                "TTTTTTTT....TTTTTTTT",
                "T~~~~~~~====~~~~~~~T",
                "~~~~~~~~====~~~~~~~~",
                "........BBBB........",
                "....................",
                "...m.........,,..m..",
                "......,,,...........",
                "T.....,,......TTTTTT",
                "TTT...............TT",
                "TTTTTTTT....TTTTTTTT").Named("OLD BRIDGE");

            a.Room(2, 1,
                "TTTTTTTT....TTTTTTTT",
                "~~~~~~~~====~~~~~~~~",
                "~~~~~~~~====~~~~~~~~",
                "......~~====~~......",
                ".....N..............",
                "....................",
                "......m.......m.....",
                "T..................T",
                "TT,,..............TT",
                "TTTTTTTT....TTTTTTTT").Named("LAKESIDE").Npc(FisherId);

            a.Room(3, 1,
                "########....########",
                "#..........#######.#",
                "#...,,......##>##..#",
                "..........m.##%##...",
                "....................",
                "...,,......f........",
                "......m.......,,....",
                "#........,,........#",
                "##................##",
                "########....########").Named("CLIFF FACE").Warp("cliff", 0, 0, 9, 7);

            a.Room(4, 1,
                "########....########",
                "#*..*......*..*....#",
                "#..g...........g...#",
                "...*..*.....*..*...#",
                "...................#",
                "...*..*..,,.*..*...#",
                "...................#",
                "#*..*...k....*..*..#",
                "#..................#",
                "########....########").Named("OLD RUINS");

            a.Room(0, 2,
                "TTTTTTTT....TTTTTTTT",
                "T..TT..........TT..T",
                "T..TT..,,..m...TT..T",
                "T.......TT..........",
                "T..m....TT...o......",
                "T....,,......o..,,..",
                "T.TT.......m........",
                "T.TT...,,......TT..T",
                "TT................TT",
                "TTTTTTTT....TTTTTTTT").Named("WEST WOODS");

            a.Room(1, 2,
                "TTTTTTTT....TTTTTTTT",
                "TTT..............TTT",
                "T....,,...TT...b...T",
                ".........TTTT.......",
                "....b....TTTT...,,..",
                "...,,....TTTT.......",
                "..........TT....b...",
                "T..,,..............T",
                "TTT...............TT",
                "TTTTTTTT....TTTTTTTT").Named("THE WOODS");

            a.Room(2, 2,
                "TTTTTTTT....TTTTTTTT",
                "T.RRRRR.......RRRR.T",
                "T.RRRRR.......RRRR.T",
                "..HHHHH..N....HH>H..",
                "..HHHHH.......F..F..",
                ".........::.........",
                "..F....::::::....F..",
                "T......::::::......T",
                "TT,.....::::.....,TT",
                "TTTTTTTT....TTTTTTTT").Named("THORNVALE VILLAGE").Npc(ElderId).Warp("shop", 0, 0, 9, 7);

            a.Room(3, 2,
                "TTTTTTTT....TTTTTTTT",
                "T.......,,.......F.T",
                "T..F.......RRRR....T",
                "...........HHHH.....",
                ".....s..............",
                "......N.............",
                "..............,,....",
                "T....F.............T",
                "TT................TT",
                "TTTTTTTT....TTTTTTTT").Named("EAST ROAD").Npc(ScoutId)
                .Sign("EAST: THE ROOTCELLAR. NORTH: CLIFFS AND THE OLD RUINS.");

            a.Room(4, 2,
                "########....########",
                "#..................#",
                "#.....#####........#",
                ".....##>##.........#",
                "...................#",
                "....m.......,,.....#",
                "..........m........#",
                "#..,,.............T#",
                "#TT...............T#",
                "TTTTTTTT....TTTTTTTT").Named("ROOTCELLAR GATE").Warp(Cellar, 1, 2, 9, 7);

            a.Room(0, 3,
                "TTTTTTTT....TTTTTTTT",
                "T......TT.........TT",
                "T..,,..TT....m.....T",
                "T...................",
                "T..TT.....o.....u...",
                "T..TT..,,...........",
                "T.........m.........",
                "T....,,.........TT.T",
                "TT................TT",
                "TTTTTTTT....TTTTTTTT").Named("SOUTH-WEST WOODS");

            a.Room(1, 3,
                "TTTTTTTT....TTTTTTTT",
                "T..................T",
                "T....~~~~~~~~~~....T",
                "....~~~~...~~~~~....",
                "....~~~~.hP~~~~~....",
                "....~~~~...~~~~~....",
                "....~~~~~~~~~~~~....",
                "T..m..............mT",
                "TT,.......P.....,TTT",
                "TTTTTTTT....TTTTTTTT").Named("THE GLADE");

            a.Room(2, 3,
                "TTTTTTTT....TTTTTTTT",
                "T,,..............,,T",
                "T,.....s......o....T",
                "..........@.........",
                ".....,,,.......,,...",
                "...o.....,,,,....o..",
                "......,,,,,.........",
                "T.......m..........T",
                "TT,,..........,,..TT",
                "TTTTTTTT....TTTTTTTT").Named("VILLAGE GREEN")
                .Sign("THORNVALE. THE VILLAGE IS NORTH. CUT TALL GRASS AND BUSHES WITH YOUR SWORD TO FIND GLINTS.");

            a.Room(3, 3,
                "TTTTTTTT....TTTTTTTT",
                "T....,,.......,,...T",
                "T..m.....oo.....m..T",
                ".......,,...........",
                "...oo.......b.......",
                "..........,,,.......",
                "....m..........oo...",
                "T.......,,.........T",
                "TT................TT",
                "TTTTTTTT....TTTTTTTT").Named("THE FIELDS");

            a.Room(4, 3,
                "TTTTTTTT....TTTTTTTT",
                "T.................TT",
                "T..p......,,.....pTT",
                "..................TT",
                ".....oo...........TT",
                "...........p......TT",
                "....,,............TT",
                "T.......m.........TT",
                "TT................TT",
                "TTTTTTTT....TTTTTTTT").Named("EAST FIELDS");

            a.Room(0, 4,
                "TTTTTTTT....TTTTTTTT",
                "T..................T",
                "T....,,....m.......T",
                "T...................",
                "T....::::::::::::::.",
                "T..::::w:::::::::::.",
                "T:::::::::::::::::::",
                "T::::::::::::::::::T",
                "T~~~~~~~~~~~~~~~~~~T",
                "TTTTTTTTTTTTTTTTTTTT").Named("WEST BEACH");

            a.Room(1, 4,
                "TTTTTTTT....TTTTTTTT",
                "T..................T",
                "T..o.....m.....o...T",
                "....................",
                "....::::::::::::....",
                "::::::::::w:::::::::",
                "::::::::::::::::::::",
                "T::::::::::::::::::T",
                "T~~~~~~~~~~~~~~~~~~T",
                "TTTTTTTTTTTTTTTTTTTT").Named("THE BEACH");

            a.Room(2, 4,
                "TTTTTTTT....TTTTTTTT",
                "T,,.....::::.....,,T",
                "T.......::::.......T",
                "........::::....m...",
                "....m...::::........",
                "::::::::::::::::::::",
                "::::::::::::::::::::",
                "T::::::::::::::::::T",
                "T~~~~~~~~~~~~~~~~~~T",
                "TTTTTTTTTTTTTTTTTTTT").Named("SOUTH ROAD");

            a.Room(3, 4,
                "TTTTTTTT....TTTTTTTT",
                "T..*...*.....*...*.T",
                "T.......oOo........T",
                "..*...*..ooo..*...*.",
                ".........g..........",
                "::::::::::::::::::::",
                ":::::::k::::::::::::",
                "T::::::::::::::::::T",
                "T~~~~~~~~~~~~~~~~~~T",
                "TTTTTTTTTTTTTTTTTTTT").Named("SOUTH RUINS").Warp("ruins", 0, 0, 9, 7);

            a.Room(4, 4,
                "TTTTTTTT....TTTTTTTT",
                "T..................T",
                "T..f..........f....T",
                "...................T",
                "......,,...........T",
                ":::::::::::::::::::T",
                "::::::::w::::::::::T",
                "T::::::::::::::::::T",
                "T~~~~~~~~~~~~~~~~~~T",
                "TTTTTTTTTTTTTTTTTTTT").Named("THE COAST");

            return a;
        }

        private static TdAreaDef Interior(string id, string name, TdTheme theme = TdTheme.Interior) =>
            new TdAreaDef { Id = id, Name = name, Theme = theme, RoomsW = 1, RoomsH = 1, Music = TdMusicTracks.Vale };

        private static TdAreaDef BuildShop()
        {
            var a = Interior("shop", "THE SHOP");
            a.Room(0, 0,
                "####################",
                "#..................#",
                "#..*....N.......*..#",
                "#..................#",
                "#....$....$....$...#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#........>.........#",
                "####################").Named("THE SHOP").Npc(ShopkeeperId)
                .Ware("boots:60", "piece:80", "tonic:20")
                .Warp(Overworld, 2, 2, 16, 4);
            return a;
        }

        private static TdAreaDef BuildCliffCave()
        {
            var a = Interior("cliff", "CLIFF CAVE");
            a.Room(0, 0,
                "####################",
                "#####..........#####",
                "####.....C......####",
                "###..............###",
                "###....f....f....###",
                "###..............###",
                "####............####",
                "#####..........#####",
                "#########>##########",
                "####################").Named("CLIFF CAVE").Chest("piece").Warp(Overworld, 3, 1, 14, 4);
            return a;
        }

        private static TdAreaDef BuildHermitCave()
        {
            var a = Interior("hermit", "HERMIT'S CAVE");
            a.Room(0, 0,
                "####################",
                "#..................#",
                "#...*.....N....*...#",
                "#..................#",
                "#....F........F....#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#........>.........#",
                "####################").Named("HERMIT'S CAVE").Npc(HermitId).Warp(Overworld, 4, 0, 5, 3);
            return a;
        }

        private static TdAreaDef BuildRuinsCave()
        {
            var a = Interior("ruins", "BURIED ROOM");
            a.Room(0, 0,
                "####################",
                "#..*............*..#",
                "#........C.........#",
                "#..................#",
                "#...m..........m...#",
                "#..................#",
                "#..*............*..#",
                "#..................#",
                "#........>.........#",
                "####################").Named("BURIED ROOM").Chest("glints:50").Warp(Overworld, 3, 4, 9, 1);
            return a;
        }
    }
}
