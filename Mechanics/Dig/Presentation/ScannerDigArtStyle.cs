using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// SCANNER: a mining-scanner / VECTOR-style line look. Everything is black; tunnel borders are a single cyan
    /// line with a short glow falling off into the rock, bedrock borders are red (cannot dig), the rock carries a
    /// faint survey grid (amber dots in dirt, blue in stone), and the scanner shows ore through the rock as hollow
    /// outlines: yellow gold, magenta iron, brighter where exposed.
    /// </summary>
    public sealed class ScannerDigArtStyle : IDigArtStyle
    {
        public DigArtStyleKind Kind => DigArtStyleKind.Scanner;
        public string Name => "SCANNER";
        public bool UsesStyledRenderer => true;

        public DigActorPalette Actors { get; } = new DigActorPalette
        {
            Helmet = new Color(236, 252, 255), Lamp = new Color(255, 255, 160), Visor = new Color(0, 255, 255),
            Suit = new Color(236, 252, 255), SuitShade = new Color(120, 200, 220), Pack = new Color(0, 200, 255),
            Boots = new Color(80, 140, 170), Outline = Color.Transparent,
            BatBody = new Color(255, 70, 200), BatWing = new Color(170, 30, 140), BatEye = new Color(255, 255, 255),
            GoldLight = new Color(255, 255, 190), Gold = new Color(255, 214, 40), GoldDark = new Color(120, 90, 10),
            IronLight = new Color(255, 200, 250), Iron = new Color(255, 80, 210), IronDark = new Color(110, 20, 90),
            DepositBase = new Color(0, 70, 90), DepositGlow = new Color(0, 255, 200), DepositCore = new Color(220, 255, 250),
            BombBody = new Color(255, 140, 40), BombFuse = new Color(255, 255, 255)
        };

        public Color ShadeCell(in DigShadeContext c, int x, int y)
        {
            var cell = c.Cell(x, y);
            int d = c.Distance(x, y);

            if (cell == DigCellType.Empty)
            {
                if (y < c.SurfaceY)
                    return Color.Black;
                if (d <= 3) return new Color(0, 40, 54);
                if (d <= 5) return new Color(2, 22, 32);
                return new Color(8, 26, 40);
            }

            if (DigSpecialCellShading.IsSpecial(cell))
                return DigSpecialCellShading.Shade(c, cell, x, y, lineLook: true);

            if (DigOres.Of(cell) is { } ore)
            {
                bool gold = cell == DigCellType.Gold, iron = cell == DigCellType.Iron;
                bool edge = c.Cell(x - 1, y) != cell || c.Cell(x + 1, y) != cell || c.Cell(x, y - 1) != cell || c.Cell(x, y + 1) != cell;
                Color line = gold ? new Color(255, 214, 40) : iron ? new Color(255, 80, 210) : ore.Light;
                Color fill = gold ? new Color(60, 46, 6) : iron ? new Color(56, 10, 44) : DigArtMath.Mix(ore.Dark, Color.Black, 0.6f);
                bool exposed = d <= 9;
                if (edge) return exposed ? line : DigArtMath.Mix(line, Color.Black, 0.45f);
                return exposed ? fill : DigArtMath.Mix(fill, Color.Black, 0.5f);
            }

            bool bedrock = cell == DigCellType.Bedrock;
            if (d <= 3)
            {
                if (y >= c.SurfaceY && c.MaxAirDistanceNear(x, y, 3) <= 4)
                    return bedrock ? new Color(90, 14, 26) : new Color(0, 74, 96);   // tiny pocket: quiet
                return bedrock ? new Color(255, 64, 84) : new Color(70, 236, 255);
            }
            if (d <= 5) return bedrock ? new Color(90, 14, 26) : new Color(0, 74, 96);
            if (d <= 7) return bedrock ? new Color(36, 4, 10) : new Color(0, 30, 42);

            if ((x & 7) == 0 && (y & 7) == 0)
            {
                if (bedrock) return new Color(60, 10, 20);
                return cell == DigCellType.Dirt ? new Color(46, 32, 12) : new Color(14, 32, 48);
            }
            if (bedrock && ((x + y) & 7) == 0)
                return new Color(24, 4, 8);
            return Color.Black;
        }
    }
}
