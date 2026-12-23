using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    public static partial class TdWorld
    {
        public const string Millrace = "d3", BossGrindback = "grindback";

        /// <summary>Where the MILLRACE's stairs put you back: the mill island in the river (global overworld tile).</summary>
        public static readonly Point OwMillGate = new Point(8, 23);

        /// <summary>
        /// THE MILLRACE (dungeon 3, round 3: item HEFT CHARM, boss GRINDBACK). Route: entry -> west GRAIN STORE (clear it:
        /// small key) -> WHEEL HALL -> east CHARM ROOM (HEFT CHARM; the way on is under deep water: STONE) -> RIVERBED HALL
        /// (wade the channel) -> BOULDER ROOM (STONE pushes the boulder onto the heavy plate: small key) -> WHEEL HALL west
        /// door -> WIND PIT (FEATHER rides the wind over the pit) -> north door -> CRUMBLE GALLERY (stone breaks the shields;
        /// the cracked floor holds only feather: GREAT KEY) -> GRINDSTONE (boss). Keys: two small keys, two locked doors,
        /// every key reachable without spending one (no order softlocks).
        /// </summary>
        private static TdAreaDef BuildMillrace()
        {
            var a = new TdAreaDef { Id = Millrace, Name = "THE MILLRACE", Theme = TdTheme.Mill, RoomsW = 4, RoomsH = 3, Dungeon = Millrace, Music = TdMusicTracks.Dungeon, BossKind = BossGrindback };

            a.Room(0, 0,
                "####################",
                "#.........^^^......#",
                "#..k......^^^...C..#",
                "#.........^^^......#",
                "#.........&&&......#",
                "#.........&&&......#",
                "#..g......^^^......#",
                "#.....k...^^^......#",
                "#.........^^^......#",
                "##..################").Named("CRUMBLE GALLERY").Chest("greatkey");

            a.Room(1, 0,
                "####################",
                "#..................#",
                "#..................#",
                "#..................#",
                "#.........Z........#",
                "#..................#",
                "#..................#",
                "#^^^^^^^....^^^^^^^#",
                "#^^^^^^^....^^^^^^^#",
                "#########EE#########").Named("GRINDSTONE").AfterBossTo(9, 2, Overworld, OwMillGate);

            a.Room(0, 1,
                "##DD################",
                "#....^^^^^^^^^^..s.#",
                "#....^^^^^^^^^^....#",
                "#....^^^^^^^^^^....#",
                "#....^^^^^^^^^^.....",
                "#....^^^^^^^^^^.....",
                "#....^^^^^^^^^^....#",
                "#.g..^^^^^^^^^^....#",
                "#....^^^^^^^^^^....#",
                "####################").Named("WIND PIT").Sign("The wind over the wheel pit carries something light.").Wind(4, 4, 12, 2, -75f, 0f);

            a.Room(1, 1,
                "#########EE#########",
                "#..*............*..#",
                "#..................#",
                "#......~~~~~~......#",
                "D......~~~~~~.......",
                "D......~~~~~~.......",
                "#......~~~~~~......#",
                "#..*............*..#",
                "#..................#",
                "#########..#########").Named("WHEEL HALL");

            a.Room(2, 1,
                "####################",
                "#.s................#",
                "#..p.....C......p..#",
                "#..................#",
                "...................#",
                "...................#",
                "#~~~~~~~~~~~~~~~~~~#",
                "#~~~~~~~~~~~~~~~~~~#",
                "#..................#",
                "#########..#########").Named("CHARM ROOM").Chest("heft").Sign("The way on is under the water. Nothing light gets down there.");

            a.Room(0, 2,
                "####################",
                "#..................#",
                "#..m....##....m....#",
                "#.......##.........#",
                "#...b...............",
                "#..............b....",
                "#.......##.........#",
                "#..m....##.........#",
                "#..................#",
                "####################").Named("GRAIN STORE").Clear("key");

            a.Room(1, 2,
                "#########..#########",
                "#~~..............~~#",
                "#~................~#",
                "#....*........*....#",
                "...................#",
                "...................#",
                "#....*........*....#",
                "#~................~#",
                "#~~......>.......~~#",
                "####################").Named("MILL DOOR").WarpTo(Overworld, OwMillGate);

            a.Room(2, 2,
                "#########..#########",
                "#...........~~~~...#",
                "#...........~~~~...#",
                "#..m........~~~~.f.#",
                "#...........~~~~....",
                "#...........~~~~....",
                "#..m........~~~~.f.#",
                "#...........~~~~...#",
                "#...........~~~~...#",
                "####################").Named("RIVERBED HALL");

            a.Room(3, 2,
                "####################",
                "#..........#####...#",
                "#..........#.C.#...#",
                "#.....Q....#...#...#",
                "...........##I##...#",
                "...................#",
                "#..................#",
                "#..................#",
                "#.....Y............#",
                "####################").Named("BOULDER ROOM").Chest("key");
            return a;
        }
    }
}
