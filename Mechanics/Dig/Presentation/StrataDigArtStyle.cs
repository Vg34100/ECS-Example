using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// STRATA: the rock is the picture. Wavy horizontal earth bands run from sand and ochre at the surface through
    /// terracotta and brick to plum and slate at depth, alternating light/dark so depth reads at a glance. Tunnels
    /// are cool blue-teal hollows, and their edges are lit from above (bright lip on floors, grass near the
    /// surface, shadow under ceilings). Ore is outlined in dark so gold and silver-blue iron pop off any band.
    /// </summary>
    public sealed class StrataDigArtStyle : IDigArtStyle
    {
        public DigArtStyleKind Kind => DigArtStyleKind.Strata;
        public string Name => "STRATA";
        public bool UsesStyledRenderer => true;

        private const int BandHeight = 20;

        private static readonly Color[] Ramp =
        {
            new Color(204, 160, 98),  // sand
            new Color(186, 124, 72),  // ochre
            new Color(166, 98, 66),   // terracotta
            new Color(140, 78, 62),   // brick
            new Color(116, 66, 70),   // plum
            new Color(90, 62, 78),    // mauve
            new Color(70, 62, 84),    // slate
            new Color(54, 56, 76)     // deep slate
        };

        public DigActorPalette Actors { get; } = new DigActorPalette
        {
            Helmet = new Color(250, 250, 244), Lamp = new Color(255, 236, 120), Visor = new Color(40, 190, 200),
            Suit = new Color(252, 206, 52), SuitShade = new Color(196, 140, 30), Pack = new Color(220, 70, 50),
            Boots = new Color(60, 40, 34), Outline = new Color(18, 14, 22),
            BatBody = new Color(38, 30, 44), BatWing = new Color(70, 52, 74), BatEye = new Color(255, 214, 60),
            GoldLight = new Color(255, 252, 200), Gold = new Color(252, 214, 64), GoldDark = new Color(150, 96, 20),
            IronLight = new Color(236, 244, 255), Iron = new Color(150, 178, 210), IronDark = new Color(70, 86, 120),
            DepositBase = new Color(44, 52, 64), DepositGlow = new Color(110, 240, 200), DepositCore = new Color(240, 255, 250),
            BombBody = new Color(40, 34, 46), BombFuse = new Color(255, 90, 60)
        };

        public Color ShadeCell(in DigShadeContext c, int x, int y)
        {
            var cell = c.Cell(x, y);
            int d = c.Distance(x, y);
            int h = c.Hash(x, y, 53);

            if (cell == DigCellType.Empty)
                return Air(c, x, y, d, h);

            if (DigSpecialCellShading.IsSpecial(cell))
                return DigSpecialCellShading.Shade(c, cell, x, y, lineLook: false);

            if (cell == DigCellType.Gold || cell == DigCellType.Iron)
            {
                bool gold = cell == DigCellType.Gold;
                bool edge = c.Cell(x - 1, y) != cell || c.Cell(x + 1, y) != cell || c.Cell(x, y - 1) != cell || c.Cell(x, y + 1) != cell;
                if (edge) return gold ? new Color(214, 160, 40) : new Color(110, 132, 170);
                if ((h % 4) == 0) return gold ? new Color(255, 252, 200) : new Color(236, 244, 255);
                return gold ? new Color(252, 214, 64) : new Color(150, 178, 210);
            }

            Color color;
            if (cell == DigCellType.Bedrock)
            {
                color = ((x + y) & 3) == 0 ? new Color(58, 56, 70) : new Color(30, 29, 38);
            }
            else
            {
                float wobble = (DigArtMath.Noise1(x * 0.021f, c.Seed + 11) - 0.5f) * 16f +
                               (DigArtMath.Noise1(x * 0.083f, c.Seed + 12) - 0.5f) * 4f;
                int band = Math.Max(0, (int)((y - c.SurfaceY + wobble) / BandHeight));
                float rampPos = c.Depth01(y) * (Ramp.Length - 1);
                int i0 = Math.Clamp((int)rampPos, 0, Ramp.Length - 1);
                int i1 = Math.Min(Ramp.Length - 1, i0 + 1);
                color = DigArtMath.Mix(Ramp[i0], Ramp[i1], rampPos - i0);
                if ((band & 1) == 1)
                    color = DigArtMath.Shift(color, -16);

                color = cell switch
                {
                    DigCellType.Granite => DigArtMath.Mix(color, new Color(170, 70, 60), 0.16f),
                    DigCellType.Diorite => DigArtMath.Mix(color, new Color(176, 170, 164), 0.3f),
                    DigCellType.Andesite => DigArtMath.Mix(color, new Color(96, 116, 100), 0.25f),
                    _ => color
                };

                if (cell == DigCellType.Dirt)
                {
                    if ((h % 13) == 0) color = DigArtMath.Shift(color, 14);
                }
                else if ((h % 9) == 0) color = DigArtMath.Shift(color, -12);
                else if ((h % 31) == 0) color = DigArtMath.Shift(color, 12);

                // Dark outline around ore so it reads on every band.
                if (IsOre(c.Cell(x - 1, y)) || IsOre(c.Cell(x + 1, y)) || IsOre(c.Cell(x, y - 1)) || IsOre(c.Cell(x, y + 1)))
                    return DigArtMath.Shift(color, -70);
            }

            if (d <= 3)
            {
                if (c.IsAir(x, y - 1))
                {
                    if (cell == DigCellType.Dirt && y < c.SurfaceY + 30)
                        return (h % 3) == 0 ? new Color(150, 200, 90) : new Color(104, 168, 70);
                    return DigArtMath.Shift(color, 44);
                }
                if (c.IsAir(x, y + 1))
                    return DigArtMath.Shift(color, -52);
                return DigArtMath.Shift(color, -24);
            }
            if (d <= 5)
                return DigArtMath.Shift(color, c.IsAir(x, y - 2) ? 16 : -10);
            return color;
        }

        private static Color Air(in DigShadeContext c, int x, int y, int d, int h)
        {
            if (y < c.SurfaceY)
            {
                float t = MathHelper.Clamp((float)y / Math.Max(1, c.SurfaceY), 0f, 1f);
                return DigArtMath.Mix(new Color(46, 70, 104), new Color(110, 136, 152), t);
            }

            float depth = c.Depth01(y);
            Color body = DigArtMath.Mix(new Color(34, 52, 68), new Color(14, 20, 38), depth);
            if (c.Wall(x, y) == DigWallType.Empty)
                body = DigArtMath.Shift(body, -8);
            int blotch = (int)((DigArtMath.Noise1(x * 0.07f + y * 0.031f, c.Seed + 21) - 0.5f) * 8f);
            body = DigArtMath.Shift(body, blotch);
            if (d <= 3) return DigArtMath.Shift(body, 16);
            if (d <= 5) return DigArtMath.Shift(body, 7);
            return body;
        }

        private static bool IsOre(DigCellType cell) => cell == DigCellType.Gold || cell == DigCellType.Iron;
    }
}
