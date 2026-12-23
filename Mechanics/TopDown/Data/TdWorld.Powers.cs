using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// Labs for the three world-scale power prototypes (round 3). Each is a 2x2 loop: three rooms for the power and a
    /// fourth that combines it with a dungeon item. Reached only through the gimmick:name scenario key, never saved.
    /// Route in every lab: NW (start) -> NE -> SE -> SW.
    /// </summary>
    public static partial class TdWorld
    {
        public const string ValesLab = "p-vales", ShrinkLab = "p-shrink", ImprintLab = "p-imprint";

        private static TdAreaDef BuildValesLab()
        {
            var a = new TdAreaDef { Id = ValesLab, Name = "TWO VALES TEST", Theme = TdTheme.Vale, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#..0.....~~~.0.....#",
                "#.s......~~~.......#",
                "#........~~~.......#",
                "#..@.....~~~........",
                "#........~~~........",
                "#........~~~.......#",
                "#........~~~.......#",
                "#........~~~.......#",
                "####################")
                .Other(
                "####################",
                "#..0.....:::.0.T...#",
                "#.s......:::...T...#",
                "#........:::...T...#",
                "#........:::...T....",
                "#........:::...T....",
                "#........:::...T...#",
                "#........:::...T...#",
                "#........:::...T...#",
                "####################")
                .Named("1 DRY RIVER").Sign("TWO VALES: at a rift stone, flip the whole vale between WAKING and WITHERED. Rivers run dry there.");
            a.Room(1, 0,
                "####################",
                "#.s................#",
                "#.0................#",
                "#......g.....g.....#",
                "...................#",
                "...................#",
                "#.........g........#",
                "#..................#",
                "#..................#",
                "################..##")
                .Other(
                "####################",
                "#.s................#",
                "#.0................#",
                "#......*.....*.....#",
                "...................#",
                "............m......#",
                "#.........*........#",
                "#...m..............#",
                "#..................#",
                "################..##")
                .Named("2 THE GUARDS SLEEP").Sign("In the withered vale the guards are stone. Other things roam there.");
            a.Room(1, 1,
                "################..##",
                "#.......#..........#",
                "#..C....#..........#",
                "#.......#..........#",
                "#####.###..........#",
                "#..~~.~~~~.........#",
                "#..~~.0~~~.......s.#",
                "...~~~~~~~.........#",
                "...~~~~~~~.........#",
                "####################")
                .Other(
                "################..##",
                "#.......#..........#",
                "#..C....#..........#",
                "#.......#..........#",
                "#####T###..........#",
                "#..:::::::.........#",
                "#..::.0:::.......s.#",
                "...:::::::.........#",
                "...:::::::.........#",
                "####################")
                .Named("3 TWO WAYS").Chest("glints:20").Sign("The garden gate is clear in one vale, the pond dry in the other.");
            a.Room(0, 1,
                "####################",
                "#.......~~~........#",
                "#.C.....~~~........#",
                "#.......~~~........#",
                "#.......~~~........#",
                "#..0....~~~....0...#",
                "#.s.....~~~........#",
                "#.......~~~.........",
                "#.......~~~.........",
                "####################")
                .Other(
                "####################",
                "#.......^^^........#",
                "#.C.....^^^........#",
                "#.......^^^........#",
                "#.......^^^........#",
                "#..0....^^^....0...#",
                "#.s.....^^^........#",
                "#.......^^^.........",
                "#.......^^^.........",
                "####################")
                .Named("4 FLOOD AND DROUGHT").Chest("glints:20").Sign("With HEFT: FEATHER rides the wind over the dry channel, STONE walks the flooded one.").OtherWind(7, 6, 5, 3, -75f, 0f);
            return a;
        }

        private static TdAreaDef BuildShrinkLab()
        {
            var a = new TdAreaDef { Id = ShrinkLab, Name = "SHRINK TEST", Theme = TdTheme.Vale, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#.........#........#",
                "#.s.......#........#",
                "#.........#........#",
                "#.........#.........",
                "#..@...j..n.........",
                "#.........#........#",
                "#.........#........#",
                "#.........#........#",
                "####################")
                .Named("1 ROOT CRACK").Sign("SHRINK: at a burrow you get small. Small, you fit through root cracks. Grow back where there is room.");
            a.Room(1, 0,
                "####################",
                "#..............C...#",
                "#.s................#",
                "#.....g.......g....#",
                "..j.....,,,,.......#",
                "........,,,,.......#",
                "#.........g........#",
                "#..................#",
                "#..................#",
                "################..##")
                .Named("2 UNSEEN").Chest("glints:20").Sign("Nothing notices someone that small. Tall grass is a wall down there.");
            a.Room(1, 1,
                "################..##",
                "#.............j....#",
                "#..................#",
                "#.....k............#",
                "S..................#",
                "S..................#",
                "#..................#",
                "#..s...............#",
                "#..................#",
                "####################")
                .Named("3 UNDERFOOT").Sign("Sneak behind a shield, then grow.");
            a.Room(0, 1,
                "####################",
                "#....#####.........#",
                "#.C..#####.........#",
                "#....#####.........#",
                "#....#####..........",
                "#....#...#..........",
                "#....%...n.j.......#",
                "#....#...#......s..#",
                "##########.........#",
                "####################")
                .Named("4 SEED IN THE CRACK").Chest("glints:20").Sign("With BLAST SEEDS: carry a seed through the crack to the cracked wall.");
            return a;
        }

        private static TdAreaDef BuildImprintLab()
        {
            var a = new TdAreaDef { Id = ImprintLab, Name = "IMPRINT TEST", Theme = TdTheme.Mire, RoomsW = 2, RoomsH = 2, Music = TdMusicTracks.Dungeon, Prototype = true };
            a.Room(0, 0,
                "####################",
                "#........^^........#",
                "#.s......^^........#",
                "#........^^........#",
                "#..@.m...^^.........",
                "#........^^.........",
                "#........^^........#",
                "#.....m..^^........#",
                "#........^^........#",
                "####################")
                .Named("1 HOPPER").Sign("IMPRINT: touch a creature to copy its trait. A mossling hops.");
            a.Room(1, 0,
                "####################",
                "#.s................#",
                "#....y........y....#",
                "#..................#",
                "...........w.......#",
                "...................#",
                "#..................#",
                "#...............w..#",
                "#..............#SS##",
                "################..##")
                .Named("2 BRAZIERS").Sign("Touch a wisp to copy its spark. Light both braziers.");
            a.Room(1, 1,
                "################..##",
                "#..................#",
                "#..k...............#",
                "#..................#",
                "S.........k........#",
                "S..................#",
                "#..................#",
                "#..s...............#",
                "#..................#",
                "####################")
                .Named("3 SHELL").Sign("A shellback lends its shell: a moment of armor that bashes what you run into.");
            a.Room(0, 1,
                "####################",
                "#.........^^^......#",
                "#.s.......^^^......#",
                "#...m.....^^^......#",
                "#.........^^^.......",
                "#.....m...^^^...m...",
                "#.........^^^......#",
                "#...m.....^^^......#",
                "#.........^^^......#",
                "####################")
                .Named("4 FEATHER HOP, STONE HOP").Sign("With HEFT: a feather hop clears the wide gap; a stone hop is short and lands hard.");
            return a;
        }
    }
}
