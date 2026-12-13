using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// CARVED: solid rock is black; only what has been dug is revealed. Every tunnel gets a bright warm rim on the
    /// rock side, a deep red band behind it and a dusky purple halo of pebbles that fades back into black, while the
    /// air side has a dark inner band and a warm brown interior. Rim hue tells the material (dirt orange, stone
    /// salmon, granite red, bedrock cold blue). Ore glows near tunnels and only glimmers when buried.
    /// </summary>
    public sealed class CarvedDigArtStyle : IDigArtStyle
    {
        public DigArtStyleKind Kind => DigArtStyleKind.Carved;
        public string Name => "CARVED";
        public bool UsesStyledRenderer => true;

        private static readonly Color Rock = new Color(5, 4, 8);
        private static readonly Color HaloNear = new Color(46, 34, 58);
        private static readonly Color Pebble = new Color(78, 56, 84);
        private static readonly Color Back = new Color(120, 60, 58);
        private static readonly Color Interior = new Color(54, 33, 34);
        private static readonly Color Void = new Color(34, 21, 27);
        private static readonly Color InnerBand = new Color(24, 13, 17);
        private static readonly Color Sky = new Color(6, 6, 16);

        public DigActorPalette Actors { get; } = new DigActorPalette
        {
            Helmet = new Color(244, 242, 236), Lamp = new Color(255, 222, 96), Visor = new Color(70, 210, 255),
            Suit = new Color(226, 230, 240), SuitShade = new Color(150, 154, 182), Pack = new Color(255, 146, 60),
            Boots = new Color(70, 52, 78), Outline = Color.Transparent,
            BatBody = new Color(214, 92, 168), BatWing = new Color(150, 60, 140), BatEye = new Color(255, 255, 220),
            GoldLight = new Color(255, 244, 160), Gold = new Color(255, 182, 52), GoldDark = new Color(176, 90, 26),
            IronLight = new Color(206, 255, 190), Iron = new Color(104, 214, 116), IronDark = new Color(36, 118, 70),
            DepositBase = new Color(60, 44, 70), DepositGlow = new Color(90, 230, 220), DepositCore = new Color(230, 255, 250),
            BombBody = new Color(214, 210, 222), BombFuse = new Color(255, 120, 60)
        };

        public Color ShadeCell(in DigShadeContext c, int x, int y)
        {
            var cell = c.Cell(x, y);
            int d = c.Distance(x, y);
            int h = c.Hash(x, y, 31);

            if (cell == DigCellType.Empty)
            {
                if (y < c.SurfaceY)
                    return (h % 211) == 0 ? new Color(110, 100, 140) : Sky;
                if (d <= 3)
                    return InnerBand;
                Color body = c.Wall(x, y) == DigWallType.Empty ? Void : Interior;
                if (c.Wall(x, y) == DigWallType.Shop)
                    body = new Color(44, 38, 52);
                // Faint vertical grain, like dripped mineral streaks.
                int grain = (int)((DigArtMath.Noise1(x * 0.18f, c.Seed + 5) - 0.5f) * 10f);
                body = DigArtMath.Shift(body, grain);
                if (d <= 5)
                    body = DigArtMath.Mix(InnerBand, body, 0.55f);
                return body;
            }

            if (DigSpecialCellShading.IsSpecial(cell))
                return DigSpecialCellShading.Shade(c, cell, x, y, lineLook: false);

            if (cell == DigCellType.Gold || cell == DigCellType.Iron)
                return Ore(c, cell, x, y, d, h);

            if (d <= 3)
                return Rim(c, cell, x, y, h);
            if (d <= 5)
                return cell == DigCellType.Bedrock ? new Color(44, 52, 84) : Back;

            if (d <= 16)
            {
                float t = (d - 6) / 10f;
                Color halo = cell == DigCellType.Bedrock ? new Color(26, 30, 50) : HaloNear;
                Color baseColor = DigArtMath.Mix(halo, Rock, t);
                // Chunky pebbles: plus-shaped 3x3 blobs on a hashed grid.
                int bx = x / 3, by = y / 3;
                int lx = x - (bx * 3), ly = y - (by * 3);
                bool corner = (lx != 1) && (ly != 1);
                if (!corner && (DigArtMath.Hash(bx, by, c.Seed + 77) % 3) == 0)
                    return DigArtMath.Mix(cell == DigCellType.Bedrock ? new Color(52, 60, 96) : Pebble, Rock, t);
                return baseColor;
            }

            if (cell == DigCellType.Bedrock)
                return (h % 41) == 0 ? new Color(34, 40, 70) : new Color(10, 11, 20);
            if ((h % 997) == 0)
                return new Color(132, 72, 70);
            if ((h % 157) == 0)
                return new Color(62, 36, 44);
            return Rock;
        }

        private static Color Rim(in DigShadeContext c, DigCellType cell, int x, int y, int h)
        {
            // Tiny air pockets (radius <= 2) read as dim dots in the rock, not as bright rings.
            if (y >= c.SurfaceY && c.MaxAirDistanceNear(x, y, 3) <= 4)
                return cell == DigCellType.Bedrock ? new Color(44, 52, 84) : new Color(104, 56, 62);

            Color rim = cell switch
            {
                DigCellType.Dirt => new Color(228, 142, 82),
                DigCellType.Granite => new Color(238, 108, 86),
                DigCellType.Diorite => new Color(226, 156, 142),
                DigCellType.Andesite => new Color(222, 132, 118),
                DigCellType.Bedrock => new Color(110, 132, 190),
                _ => new Color(234, 126, 106)
            };

            // Moss on shallow dirt floors.
            if (cell == DigCellType.Dirt && c.IsAir(x, y - 1) && y < c.SurfaceY + 46)
                rim = (h % 5) == 0 ? new Color(150, 214, 96) : new Color(86, 176, 76);

            if ((h % 7) == 0)
                rim = DigArtMath.Shift(rim, 18);
            return rim;
        }

        private static Color Ore(in DigShadeContext c, DigCellType cell, int x, int y, int d, int h)
        {
            bool gold = cell == DigCellType.Gold;
            bool edge = c.Cell(x - 1, y) != cell || c.Cell(x + 1, y) != cell || c.Cell(x, y - 1) != cell || c.Cell(x, y + 1) != cell;
            Color main = gold ? new Color(255, 182, 52) : new Color(104, 214, 116);
            Color light = gold ? new Color(255, 244, 160) : new Color(206, 255, 190);
            Color dark = gold ? new Color(176, 90, 26) : new Color(36, 118, 70);

            Color color = edge ? dark : ((h % 5) == 0 ? light : main);
            if (d <= 9)
                return color;
            // Buried: a dim glimmer so veins can be found but don't shout.
            return (h % 3) == 0 ? DigArtMath.Mix(color, Rock, 0.55f) : DigArtMath.Mix(dark, Rock, 0.78f);
        }
    }
}
