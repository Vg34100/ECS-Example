namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// Test areas for the three main-gimmick prototypes (round 2). Each is a 2x2 loop of rooms, one situation per room:
    /// traversal, a puzzle, combat, and one that mixes them. Reached only through the gimmick:name scenario key.
    /// Route in every lab: NW (start) -> NE -> SE -> SW.
    /// </summary>
    public static partial class TdWorld
    {
        public const string SwapLab = "g-swap", HeftLab = "g-heft", BindLab = "g-bind";

        private static TdAreaDef BuildSwapLab()
        {
            var a = new TdAreaDef { Id = SwapLab, Name = "SWAP TEST", Theme = TdTheme.Mire, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#.........^^^......#",
                "#.s.......^^^......#",
                "#.........^^^......#",
                "#.........^^^.......",
                "#..@......^^^..t....",
                "#.........^^^......#",
                "#.........^^^......#",
                "#.........^^^......#",
                "####################").Named("1 CHASM").Sign("SWAP: throw a swap seed and trade places with what it hits. Hit the totem across the gap.");
            a.Room(1, 0,
                "####################",
                "#.......^^^........#",
                "#.......^^^........#",
                "#.......^^^........#",
                "........^^^........#",
                "......_.^^^.t......#",
                "#.......^^^........#",
                "#.s.....^^^........#",
                "#.......^^^.....II.#",
                "################..##").Named("2 PLATE").Sign("The gate needs weight on the plate. Stand on it, then swap with the totem.");
            a.Room(1, 1,
                "################..##",
                "#..................#",
                "#..k...............#",
                "#..................#",
                "S...........k......#",
                "S..................#",
                "#......k...........#",
                "#..................#",
                "#..................#",
                "####################").Named("3 SHELLBACKS");
            a.Room(0, 1,
                "####################",
                "#.....^^^....^^^...#",
                "#.....^^^....^^^...#",
                "#..s..^^^....^^^...#",
                "#...t.^^^.t..^^^....",
                "#.....^^^....^^^....",
                "#.m...^^^....^^^...#",
                "#.....^^^....^^^...#",
                "#.....^^^.m..^^^...#",
                "####################").Named("4 RELAY").Sign("Two gaps, two totems. A swapped enemy is dazed for a moment.");
            return a;
        }

        private static TdAreaDef BuildHeftLab()
        {
            var a = new TdAreaDef { Id = HeftLab, Name = "HEFT TEST", Theme = TdTheme.Cellar, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#.........~~~......#",
                "#.s.......~~~......#",
                "#.........~~~......#",
                "#.........~~~.......",
                "#..@......~~~.......",
                "#.........~~~......#",
                "#.........~~~......#",
                "#.........~~~......#",
                "####################").Named("1 RIVERBED").Sign("HEFT: switch between FEATHER and STONE. Stone sinks and walks the riverbed.");
            a.Room(1, 0,
                "####################",
                "#..................#",
                "#..s...............#",
                "#.....Q............#",
                "...................#",
                "...................#",
                "#..................#",
                "#.....Y.........II.#",
                "#...............II.#",
                "################..##").Named("2 BOULDER").Sign("Only stone can push the boulder. The heavy plate wants it.");
            a.Room(1, 1,
                "################..##",
                "#....^^^^^^^^......#",
                "#....^^^^^^^^......#",
                "#....^^^^^^^^......#",
                ".....^^^^^^^^...s..#",
                ".....^^^^^^^^......#",
                "#....^^^^^^^^......#",
                "#....^^^^^^^^......#",
                "#....^^^^^^^^......#",
                "####################").Named("3 UPDRAFT").Sign("Feather rides the wind over the pit. Stone drops.")
                .Wind(4, 4, 10, 2, -75f, 0f);
            a.Room(0, 1,
                "####################",
                "#.........^^^^.....#",
                "#..k......&&&&.....#",
                "#.........&&&&.....#",
                "#.........^^^^......",
                "#.s.......^^^^......",
                "#.........&&&&.....#",
                "#..k......&&&&.....#",
                "#.........^^^^.....#",
                "####################").Named("4 CRUMBLE").Sign("Stone breaks a shield and shrugs off hits. Cracked floor holds feather, not stone.");
            return a;
        }

        private static TdAreaDef BuildBindLab()
        {
            var a = new TdAreaDef { Id = BindLab, Name = "BIND TEST", Theme = TdTheme.Vale, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#.......^^^^^......#",
                "#.s.....^^^^^......#",
                "#.......^^^^^......#",
                "#......P^^^^^P......",
                "#..@....^^^^^.......",
                "#.......^^^^^......#",
                "#.......^^^^^......#",
                "#.......^^^^^......#",
                "####################").Named("1 VINE BRIDGE").Sign("BIND: tie a vine between two things. Two posts make a bridge.");
            a.Room(1, 0,
                "####################",
                "#........^.........#",
                "#..s.....^....q....#",
                "#........^.........#",
                ".........^.........#",
                "....P....^...q.....#",
                "#........^.........#",
                "#........^...._....#",
                "#........^....P.II.#",
                "################..##").Named("2 CRATES").Sign("The lighter end is pulled to the heavier. A crate in a pit fills it.");
            a.Room(1, 1,
                "################..##",
                "#.s................#",
                "#...m..........m...#",
                "#..................#",
                "S.....P............#",
                "S..........k.......#",
                "#..................#",
                "#...m..........m...#",
                "#..................#",
                "####################").Named("3 TIED UP").Sign("Tie two enemies and they slam together. Tie one to a post and it is yanked.");
            a.Room(0, 1,
                "####################",
                "#........^^^^^^^...#",
                "#..s.....^^^^^^^...#",
                "#........^^^^^^^...#",
                "#........^^.P.^^....",
                "#....P...^^...^^....",
                "#........^^^^^^^...#",
                "#........^^^^^^^...#",
                "#........^^^^^^^...#",
                "####################").Named("4 PULL").Sign("Tie a post, then throw again past it: you are the lighter end.");
            return a;
        }
    }
}
