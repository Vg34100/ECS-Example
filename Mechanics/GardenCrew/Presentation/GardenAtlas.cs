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
    }
}
