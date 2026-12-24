using ECS_Base.Mechanics.Rendering3D.Utilities;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// Tiles of the N64-style atlas shipped with the character models (Content/GardenCrew/n64_atlas.png: 512 px,
    /// 32 px tiles, painted in this order by the original Blockbench scene script). Terrain and props reuse it.
    /// </summary>
    public static class GardenAtlas
    {
        public const string Folder = "Content/GardenCrew";
        public const string ModelFile = "garden_crew.obj";
        public const string AtlasFile = "n64_atlas.png";
        private const int Tile = 32, Size = 512;

        private static AtlasRect T(int i) => AtlasRect.Grid(i, Tile, Size);

        public static readonly AtlasRect Grass = T(0), Grass2 = T(1), Grass3 = T(2), Dirt = T(3), Edge = T(4), Soil = T(5),
            Leaf = T(6), Blade = T(7), Autumn = T(8), AutumnDark = T(9), LeafDark = T(10), Leafy = T(11), Rock = T(12), RockWarm = T(13),
            Pot = T(14), PotRim = T(15), Stem = T(16), Petal = T(17), FlowerCenter = T(18), Berry = T(19), Calyx = T(20), Bark = T(21),
            Plank = T(22), MushCap = T(23), MushStem = T(24), Clover = T(25), Hill = T(26), Hill2 = T(27), TreeCrown = T(28), Fence = T(29),
            Sky = T(30), Cloud = T(31), Skin = T(32), Straw = T(34), HatBand = T(35), Shell = T(45), Belly = T(46), BugLeg = T(47),
            Black = T(43), White = T(44), Stone = T(50), Moss = T(51), Glow = T(52), Wing = T(54);

        /// <summary>Round-3 tiles painted by tools/garden-atlas-tiles.py (creatures, loot, treasures).</summary>
        public static readonly AtlasRect Mite = T(56), MiteDark = T(57), BulbPetal = T(58), BulbMouth = T(59), Beetle = T(60), BeetleDark = T(61),
            Grub = T(62), GrubDark = T(63), MothWing = T(64), MothFur = T(65), Iron = T(66), IronDark = T(67), Horn = T(68),
            Acorn = T(69), AcornCap = T(70), Seed = T(71), Gold = T(72), DialFace = T(73), Silver = T(74), Glass = T(75),
            Brass = T(76), Thread = T(77), Coin = T(78), Cocoon = T(79);

        /// <summary>Round-4 tiles (the three new helpers, fairy loot, new landmarks).</summary>
        public static readonly AtlasRect RedCloth = T(80), RedDark = T(81), Cotton = T(82), HoodDark = T(83), LeafCloak = T(84), Staff = T(85),
            Pollen = T(86), Spore = T(87), Hose = T(88), PetalPink = T(89), Compost = T(90), Boot = T(91);
    }
}
