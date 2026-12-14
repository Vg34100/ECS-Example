using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// The original look. In game it is drawn by DigTerrainRenderSystem's own code path and the plain
    /// ShapeComponent rectangles (UsesStyledRenderer = false); ShadeCell mirrors those colours so tests and
    /// tools can rasterize it too.
    /// </summary>
    public sealed class ClassicDigArtStyle : IDigArtStyle
    {
        public DigArtStyleKind Kind => DigArtStyleKind.Classic;
        public string Name => "CLASSIC";
        public bool UsesStyledRenderer => false;

        public DigActorPalette Actors { get; } = new DigActorPalette
        {
            Helmet = new Color(208, 226, 245), Lamp = new Color(255, 230, 120), Visor = new Color(90, 140, 190),
            Suit = new Color(208, 226, 245), SuitShade = new Color(160, 176, 196), Pack = new Color(120, 130, 150),
            Boots = new Color(70, 70, 80), Outline = Color.Transparent,
            BatBody = new Color(110, 70, 150), BatWing = new Color(90, 56, 124), BatEye = new Color(255, 230, 230),
            GoldLight = new Color(255, 230, 130), Gold = new Color(246, 194, 68), GoldDark = new Color(170, 120, 40),
            IronLight = new Color(200, 160, 140), Iron = new Color(156, 116, 96), IronDark = new Color(100, 72, 60),
            DepositBase = new Color(46, 56, 66), DepositGlow = new Color(90, 220, 170), DepositCore = new Color(200, 255, 235),
            BombBody = new Color(32, 32, 32), BombFuse = new Color(255, 160, 80)
        };

        public DigFxPalette Fx => DigFxPalette.Legacy;

        public Color ShadeCell(in DigShadeContext c, int x, int y)
        {
            var cell = c.Cell(x, y);
            if (cell != DigCellType.Empty)
                return CellColor(cell, x, y, c);
            var wall = WallColor(c.Wall(x, y), x, y, c);
            // The classic path alpha-blends non-premultiplied wall colours over black: the visible result is the RGB.
            return wall.A == 0 ? Color.Transparent : new Color(wall.R, wall.G, wall.B);
        }

        private static Color CellColor(DigCellType cell, int x, int y, in DigShadeContext c)
        {
            int noise = c.Hash(x, y, 0);
            int shade = (noise & 7) - 3;
            Color baseColor = cell switch
            {
                DigCellType.Dirt => new Color(105 + shade, 69 + shade, 42 + shade),
                DigCellType.Andesite => new Color(88 + shade, 94 + shade, 92 + shade),
                DigCellType.Diorite => new Color(112 + shade, 112 + shade, 108 + shade),
                DigCellType.Granite => new Color(104 + shade, 82 + shade, 74 + shade),
                DigCellType.Gold => new Color(212 + (shade * 2), 166 + shade, 45),
                DigCellType.Iron => new Color(142 + shade, 105 + shade, 84 + shade),
                DigCellType.Copper or DigCellType.Cobalt or DigCellType.Emberite => DigOres.Of(cell).Main,
                DigCellType.Bedrock => new Color(28, 30, 38),
                _ => new Color(76 + shade, 80 + shade, 88 + shade)
            };
            Color depthTint = Color.Lerp(new Color(116, 88, 58), new Color(60, 62, 70), c.Depth01(y));
            return Color.Lerp(baseColor, depthTint, cell == DigCellType.Dirt ? 0.08f : 0.12f);
        }

        private static Color WallColor(DigWallType wall, int x, int y, in DigShadeContext c)
        {
            int shade = (c.Hash(x, y, 811) & 7) - 3;
            return wall switch
            {
                DigWallType.Dirt => new Color(58 + shade, 42 + shade, 31 + shade, 132),
                DigWallType.Stone => new Color(42 + shade, 45 + shade, 52 + shade, 145),
                DigWallType.Andesite => new Color(48 + shade, 54 + shade, 52 + shade, 145),
                DigWallType.Diorite => new Color(68 + shade, 68 + shade, 65 + shade, 145),
                DigWallType.Granite => new Color(62 + shade, 46 + shade, 42 + shade, 145),
                DigWallType.Shop => new Color(55 + shade, 42 + shade, 34 + shade, 170),
                _ => Color.Transparent
            };
        }
    }
}
