using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// CARVED (the default): solid rock is black; only what has been dug is revealed. Every tunnel gets a bright rim on
    /// the rock side, a deep band behind it and a halo of pebbles fading back into black; the air side shows a darker
    /// back wall (so a hole reads as a hole; hand-drawn tiles from DigBackWalls when the art is loaded) with props growing off the rims. Each biome has its own palette:
    /// TOPSOIL warm earth (orange rims, dusky purple halo, packed-earth wall, roots, moss, grass),
    /// STONE CAVERNS cold mineral (pale ice-blue rims, slate block wall, stalactites, glowing mushrooms),
    /// MAGMA DEEP hot basalt (red-orange rims, ember halo, cracked basalt wall with glowing seams, violet shards).
    /// Bedrock is grey and hatched; ore glows near tunnels and only glimmers when buried. Props only ever paint air
    /// cells next to plain rock (never ore, never solid cells), and fossils only deep inside rock, dim.
    /// </summary>
    public sealed class CarvedDigArtStyle : IDigArtStyle
    {
        public DigArtStyleKind Kind => DigArtStyleKind.Carved;
        public string Name => "CARVED";
        public bool UsesStyledRenderer => true;

        private static readonly Color Rock = new Color(5, 4, 8);
        private static readonly Color Sky = new Color(8, 8, 20);
        private static readonly Color SkyLow = new Color(30, 18, 40);

        /// <summary>Per-biome colours.</summary>
        private sealed class Biome
        {
            public Color HaloNear, Pebble, Band, Rim, RimAlt, Wall, WallDark, Mortar, Void, InnerBand;
            public Color PropA, PropB, PropTip, Glow, GlowAlt;
        }

        private static readonly Biome Topsoil = new Biome
        {
            HaloNear = new Color(46, 34, 58), Pebble = new Color(78, 56, 84), Band = new Color(120, 60, 58),
            Rim = new Color(228, 142, 82), RimAlt = new Color(226, 156, 120),
            Wall = new Color(40, 25, 26), WallDark = new Color(35, 22, 23), Mortar = new Color(27, 16, 19), Void = new Color(25, 15, 19), InnerBand = new Color(17, 9, 12),
            PropA = new Color(122, 82, 54), PropB = new Color(86, 168, 72), PropTip = new Color(160, 112, 72), Glow = new Color(236, 224, 170), GlowAlt = new Color(120, 206, 92),
        };

        private static readonly Biome Caverns = new Biome
        {
            HaloNear = new Color(24, 36, 56), Pebble = new Color(48, 68, 94), Band = new Color(56, 80, 108),
            Rim = new Color(150, 200, 222), RimAlt = new Color(184, 206, 218),
            Wall = new Color(25, 30, 42), WallDark = new Color(21, 25, 36), Mortar = new Color(14, 17, 26), Void = new Color(16, 18, 28), InnerBand = new Color(10, 11, 18),
            PropA = new Color(96, 116, 142), PropB = new Color(176, 186, 198), PropTip = new Color(176, 202, 222), Glow = new Color(84, 226, 204), GlowAlt = new Color(230, 120, 206),
        };

        private static readonly Biome Deep = new Biome
        {
            HaloNear = new Color(58, 20, 22), Pebble = new Color(98, 38, 32), Band = new Color(146, 46, 34),
            Rim = new Color(255, 116, 70), RimAlt = new Color(255, 160, 92),
            Wall = new Color(30, 14, 17), WallDark = new Color(25, 11, 14), Mortar = new Color(20, 9, 11), Void = new Color(21, 9, 11), InnerBand = new Color(13, 6, 8),
            PropA = new Color(72, 30, 40), PropB = new Color(196, 96, 226), PropTip = new Color(250, 186, 255), Glow = new Color(190, 70, 30), GlowAlt = new Color(255, 140, 60),
        };

        public DigActorPalette Actors { get; } = new DigActorPalette
        {
            Helmet = new Color(244, 238, 222), Lamp = new Color(255, 222, 96), Visor = new Color(70, 210, 255),
            Suit = new Color(222, 228, 238), SuitShade = new Color(140, 146, 176), Pack = new Color(255, 140, 52),
            Boots = new Color(70, 52, 78), Outline = Color.Transparent,
            BatBody = new Color(214, 92, 168), BatWing = new Color(150, 60, 140), BatEye = new Color(255, 255, 220),
            GoldLight = new Color(255, 232, 120), Gold = new Color(240, 192, 50), GoldDark = new Color(160, 106, 24),
            IronLight = new Color(214, 132, 92), Iron = new Color(168, 88, 60), IronDark = new Color(96, 52, 44),
            DepositBase = new Color(60, 44, 70), DepositGlow = new Color(90, 230, 220), DepositCore = new Color(230, 255, 250),
            BombBody = new Color(214, 210, 222), BombFuse = new Color(255, 120, 60)
        };

        public DigFxPalette Fx { get; } = new DigFxPalette
        {
            Dirt = new Color(214, 128, 76), Rock = new Color(150, 120, 150), Gold = new Color(255, 212, 80), Iron = new Color(196, 110, 74),
            BarGold = new Color(255, 232, 130), BarIron = new Color(226, 150, 108), Crystal = new Color(120, 240, 250), Magma = new Color(255, 120, 50),
            Spark = new Color(255, 214, 120), SparkStone = new Color(255, 236, 200), SparkEnd = new Color(255, 90, 60, 0),
            Glint = new Color(240, 220, 230), GlintGold = new Color(255, 248, 170), GlintCrystal = new Color(210, 255, 255),
            Dust = new Color(110, 84, 110), Collapse = new Color(130, 92, 100), Smoke = new Color(96, 76, 100), Ember = new Color(255, 170, 80),
            Hurt = new Color(255, 80, 110), Death = new Color(222, 228, 238), ImpactRing = new Color(255, 236, 220),
        };

        /// <summary>Biome at row <paramref name="y"/> with a dithered boundary (a few cells of mixing).</summary>
        private static Biome BiomeAt(in DigShadeContext c, int x, int y)
        {
            int jitter = (c.Hash(x >> 1, y, 5) % 7) - 3;
            var biome = c.BiomeAt(y + jitter);
            return biome == DigBiomes.Deep ? Deep : biome == DigBiomes.Caverns ? Caverns : Topsoil;
        }

        public Color ShadeCell(in DigShadeContext c, int x, int y)
        {
            var cell = c.Cell(x, y);
            int d = c.Distance(x, y);
            int h = c.Hash(x, y, 31);

            if (cell == DigCellType.Empty)
                return Air(c, x, y, d, h);

            if (DigSpecialCellShading.IsSpecial(cell))
                return DigSpecialCellShading.Shade(c, cell, x, y, lineLook: false);

            if (DigOres.IsOre(cell))
                return Ore(c, cell, x, y, d, h);

            return RockShade(c, BiomeAt(c, x, y), cell, x, y, d, h);
        }

        /// <summary>Column of a biome in Content/Dig/Art/ground.png.</summary>
        private static int GroundColumn(Biome b) => b == Deep ? 2 : b == Caverns ? 1 : 0;

        /// <summary>Row of a material in ground.png: 0 soil, 1 rock, 2 strata.</summary>
        private static int GroundRow(DigCellType cell) => cell switch
        {
            DigCellType.Dirt => 0,
            DigCellType.Andesite or DigCellType.Diorite => 2,
            _ => 1,
        };

        /// <summary>Solid (non-ore) terrain: rim, band, halo, black interior. With the hand-drawn ground tiles loaded,
        /// the band and halo show the biome's rock texture fading into black, and the interior keeps a faint trace of it.</summary>
        private static Color RockShade(in DigShadeContext c, Biome b, DigCellType cell, int x, int y, int d, int h)
        {
            bool bedrock = cell == DigCellType.Bedrock;
            if (d <= 3)
                return Rim(c, b, cell, x, y, h);
            if (d <= 5)
            {
                if (bedrock) return ((x + y) & 1) == 0 ? new Color(52, 54, 72) : new Color(36, 38, 52);
                if (DigArtAssets.Ground != null)
                    return DigArtMath.Mix(b.Band, Lift(DigArtAssets.GroundAt(GroundColumn(b), GroundRow(cell), x, y)), 0.45f);
                return b.Band;
            }

            if (!bedrock && DigArtAssets.Ground != null)
            {
                var tile = DigArtAssets.GroundAt(GroundColumn(b), GroundRow(cell), x, y);
                if (d <= 22)
                {
                    float t = MathHelper.Clamp((d - 6) / 16f, 0f, 1f);
                    if (d >= 8 && Fossil(c, x, y, out var fossil))
                        return DigArtMath.Mix(fossil, Rock, 0.2f + t * 0.5f);
                    return DigArtMath.Mix(tile, Rock, t * t * 0.7f + t * 0.15f);
                }
                if ((h % 997) == 0)
                    return DigArtMath.Mix(b.Band, Rock, 0.2f);
                return DigArtMath.Mix(tile, Rock, 0.84f);
            }

            if (d <= 16)
            {
                float t = (d - 6) / 10f;
                Color halo = bedrock ? new Color(28, 30, 40) : b.HaloNear;
                if (!bedrock && d >= 8 && Fossil(c, x, y, out var bone))
                    return DigArtMath.Mix(bone, Rock, t * 0.5f);
                Color baseColor = DigArtMath.Mix(halo, Rock, t);
                // Chunky pebbles: plus-shaped 3x3 blobs on a hashed grid.
                int bx = x / 3, by = y / 3;
                int lx = x - (bx * 3), ly = y - (by * 3);
                bool corner = (lx != 1) && (ly != 1);
                if (!corner && (DigArtMath.Hash(bx, by, c.Seed + 77) % 3) == 0)
                    return DigArtMath.Mix(bedrock ? new Color(58, 60, 78) : b.Pebble, Rock, t);
                return baseColor;
            }

            if (bedrock)
                return (h % 41) == 0 ? new Color(40, 42, 56) : new Color(11, 11, 16);
            if ((h % 997) == 0)
                return DigArtMath.Mix(b.Band, Rock, 0.2f);
            if ((h % 157) == 0)
                return DigArtMath.Mix(b.HaloNear, Rock, 0.3f);
            return Rock;
        }

        // ---------------- air: sky, back wall, props ----------------

        private static Color Air(in DigShadeContext c, int x, int y, int d, int h)
        {
            if (y < c.SurfaceY)
            {
                if (d <= 9 && DigCarvedProps.TryStanding(c, Topsoil.PropA, Topsoil.PropB, Topsoil.Glow, Topsoil.GlowAlt, PropSet.Topsoil, x, y, out var grass))
                    return grass;
                float t = c.SurfaceY <= 0 ? 0f : (float)y / c.SurfaceY;
                Color sky = DigArtMath.Mix(Sky, SkyLow, t * t);
                if ((h % 173) == 0) return new Color(150, 140, 190);
                if ((h % 61) == 0) return DigArtMath.Mix(sky, new Color(90, 84, 130), 0.6f);
                return sky;
            }

            var b = BiomeAt(c, x, y);
            var set = b == Deep ? PropSet.Deep : b == Caverns ? PropSet.Caverns : PropSet.Topsoil;
            if (d <= 13)
            {
                if (DigCarvedProps.TryHanging(c, b.PropA, b.PropB, b.PropTip, b.GlowAlt, set, x, y, out var hang)) return hang;
                if (DigCarvedProps.TryStanding(c, b.PropA, b.PropB, b.Glow, b.GlowAlt, set, x, y, out var stand)) return stand;
            }

            if (d <= 3)
                return b.InnerBand;
            var wall = c.Wall(x, y);
            Color body;
            // The hand-drawn back wall (DigBackWalls); the stone-brick walls (cavern slate blocks, shop planks) stay as
            // they are, and without the art loaded (tests) the procedural back walls below are used.
            var sheet = DigArtAssets.BackWalls;
            bool textured = sheet != null && DigBackWalls.UsesTexture(wall, GroundColumn(b));
            if (textured)
                body = DigBackWalls.Shade(sheet, c.BackWall, GroundColumn(b), c.Seed, x, y, d, wall != DigWallType.Empty, b.InnerBand);
            else
                body = wall == DigWallType.Empty ? b.Void : BackWall(c, b, set, x, y);
            if (wall == DigWallType.Shop)
                body = ((x / 4 + y / 3) & 1) == 0 ? new Color(48, 42, 56) : new Color(42, 36, 50); // plank floor tiles of a shop room
            if (d <= 5)
                body = DigArtMath.Mix(b.InnerBand, body, textured ? 0.7f : 0.55f);
            return body;
        }

        /// <summary>Back wall behind dug tunnels: packed earth (TOPSOIL), slate blocks (CAVERNS), cracked basalt (DEEP).</summary>
        private static Color BackWall(in DigShadeContext c, Biome b, PropSet set, int x, int y)
        {
            switch (set)
            {
                case PropSet.Caverns:
                {
                    // Offset blocks 9x6 with dark mortar and a lit top edge.
                    int row = y / 6;
                    int ox = (row & 1) * 4 + (DigArtMath.Hash(row, 0, c.Seed + 9) % 3);
                    int bx = (x + ox) / 9;
                    int lx = (x + ox) - bx * 9, ly = y - row * 6;
                    if (lx == 0 || ly == 0) return b.Mortar;
                    int shade = (DigArtMath.Hash(bx, row, c.Seed + 13) % 5) - 2;
                    Color face = DigArtMath.Shift((DigArtMath.Hash(bx, row, c.Seed + 17) & 3) == 0 ? b.WallDark : b.Wall, shade);
                    return ly == 1 ? DigArtMath.Shift(face, 5) : face;
                }
                case PropSet.Deep:
                {
                    // Basalt: big irregular cells, seams between them; a few seams glow.
                    int cx = x / 7, cy = y / 6;
                    float best = float.MaxValue, second = float.MaxValue;
                    int bestId = 0;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int gx = cx + ox, gy = cy + oy;
                            int hh = DigArtMath.Hash(gx, gy, c.Seed + 23);
                            float px = gx * 7 + (hh % 7), py = gy * 6 + ((hh >> 4) % 6);
                            float dd = (px - x) * (px - x) + (py - y) * (py - y);
                            if (dd < best) { second = best; best = dd; bestId = hh; }
                            else if (dd < second) second = dd;
                        }
                    if (second - best < 5f)
                        return (bestId % 9) == 0 ? new Color(120, 42, 20) : b.Mortar;
                    return DigArtMath.Shift((bestId & 1) == 0 ? b.Wall : b.WallDark, (bestId % 5) - 2);
                }
                default:
                {
                    // Packed earth: wavy strata streaks, the odd embedded pebble and root fibre.
                    float wave = DigArtMath.Noise1(x * 0.09f, c.Seed + 41) * 3f;
                    int band = (int)((y + wave) / 5f);
                    Color face = (DigArtMath.Hash(band, 0, c.Seed + 43) & 1) == 0 ? b.Wall : b.WallDark;
                    int h = c.Hash(x, y, 47);
                    if ((int)(y + wave) % 6 == 0 && (h % 3) == 0) return b.Mortar;
                    if ((h % 97) == 0) return DigArtMath.Mix(b.Pebble, face, 0.4f);
                    int grain = (int)((DigArtMath.Noise1(x * 0.18f, c.Seed + 5) - 0.5f) * 5f);
                    return DigArtMath.Shift(face, grain);
                }
            }
        }

        // ---------------- rock side ----------------

        private static Color Rim(in DigShadeContext c, Biome b, DigCellType cell, int x, int y, int h)
        {
            // Tiny air pockets (radius <= 2) read as dim dots in the rock, not as bright rings.
            if (y >= c.SurfaceY && c.MaxAirDistanceNear(x, y, 3) <= 4)
                return cell == DigCellType.Bedrock ? new Color(52, 54, 72) : DigArtMath.Mix(b.Band, Rock, 0.1f);

            if (cell == DigCellType.Bedrock)
                return ((x + y) % 3) == 0 ? new Color(196, 198, 214) : new Color(150, 152, 172);

            Color rim = cell switch
            {
                DigCellType.Dirt => b == Topsoil ? b.Rim : DigArtMath.Mix(b.Rim, new Color(228, 142, 82), 0.35f),
                DigCellType.Granite => DigArtMath.Mix(b.Rim, new Color(255, 104, 86), 0.4f),
                DigCellType.Diorite or DigCellType.Andesite => b.RimAlt,
                _ => b.Rim,
            };

            // Moss and grass on shallow dirt floors.
            if (b == Topsoil && cell == DigCellType.Dirt && c.IsAir(x, y - 1) && y < c.SurfaceY + 46)
                rim = (h % 5) == 0 ? new Color(150, 214, 96) : new Color(86, 176, 76);
            // A frosting of glitter on cavern floors; hot glow on deep ceilings.
            else if (b == Caverns && c.IsAir(x, y - 1) && (h % 6) == 0)
                rim = new Color(220, 238, 246);
            else if (b == Deep && c.IsAir(x, y + 1) && (h % 4) == 0)
                rim = new Color(255, 196, 110);

            if ((h % 7) == 0)
                rim = DigArtMath.Shift(rim, 18);
            return rim;
        }

        private static readonly Color DeepIronOutline = new Color(30, 22, 30);
        private static readonly Color DeepIronSteel = new Color(214, 216, 232);

        /// <summary>True if a 4-neighbour of host pixel (x, y) is an ore-tile nugget pixel of the same ore cell.</summary>
        private static bool TouchesNugget(in DigShadeContext c, DigCellType cell, int atlas, int x, int y)
        {
            for (int k = 0; k < 4; k++)
            {
                int nx = x + (k == 0 ? -1 : k == 1 ? 1 : 0), ny = y + (k == 2 ? -1 : k == 3 ? 1 : 0);
                if (c.Cell(nx, ny) != cell) continue;
                int flip = DigArtMath.Hash(nx >> 4, ny >> 4, c.Seed + 313) & 3;
                if (DigArtAssets.OreAt(atlas, nx, ny, flip).A > 0) return true;
            }
            return false;
        }

        /// <summary>Exposed ore nuggets are lifted a little so they hold up under the darkness overlay.</summary>
        private static Color Bright(Color c) => new Color(Math.Min(255, c.R * 9 / 8 + 10), Math.Min(255, c.G * 9 / 8 + 10), Math.Min(255, c.B * 9 / 8 + 10));

        /// <summary>Brightens a ground tile pixel a little for the band right behind the rim.</summary>
        private static Color Lift(Color c) => new Color(Math.Min(255, c.R + 14), Math.Min(255, c.G + 12), Math.Min(255, c.B + 12));

        /// <summary>
        /// Ore cells: with the hand-drawn ore tiles loaded, each ore shows its own veins/nuggets (ores.png, mirrored per
        /// 16x16 block) in a host rock that is shaded exactly like the surrounding rock (so tunnel rims stay continuous),
        /// tinted slightly toward the ore. Buried ore (more than 9 cells from air) only shows its veins dimly.
        /// Colours come from the ore table (DigOres): gold is gold, iron is rusty red-brown with steel flecks.
        /// </summary>
        private static Color Ore(in DigShadeContext c, DigCellType cell, int x, int y, int d, int h)
        {
            var ore = DigOres.Of(cell);
            if (DigArtAssets.Ores != null)
            {
                var b = BiomeAt(c, x, y);
                int flip = DigArtMath.Hash(x >> 4, y >> 4, c.Seed + 313) & 3;
                var px = DigArtAssets.OreAt(ore.Atlas, x, y, flip);
                var host = b == Topsoil ? DigCellType.Dirt : DigCellType.Stone;
                // Iron on DEEP's red rock: the rust nuggets melt into the red, so they get a dark outline (in the
                // host rock around them and on their own edge pixels) and a steel lift.
                bool deepIron = ore.PaysIron && b == Deep;
                if (px.A == 0)
                {
                    // Host rock, stained by the ore so the deposit reads as a patch from a distance.
                    var matrix = RockShade(c, b, host, x, y, d, h);
                    if (deepIron && d <= 16 && TouchesNugget(c, cell, ore.Atlas, x, y))
                        return DigArtMath.Mix(DeepIronOutline, matrix, d <= 9 ? 0.05f : 0.4f);
                    if (deepIron)
                        return d <= 16 ? DigArtMath.Mix(matrix, DeepIronOutline, d <= 9 ? 0.35f : 0.15f) : matrix; // darker bed, not more red
                    return d <= 9 ? DigArtMath.Mix(matrix, ore.Dark, 0.42f) : d <= 16 ? DigArtMath.Mix(matrix, ore.Dark, 0.2f) : matrix;
                }
                if (deepIron)
                {
                    bool rim = px.R + px.G + px.B < 230; // the tile's dark edge pixels
                    // Steel-grey nuggets with a hot rust edge read against the red basalt (plain rust disappears in it).
                    Color lit = rim ? DigArtMath.Mix(DeepIronOutline, px, 0.25f) : DigArtMath.Mix(Bright(px), DeepIronSteel, 0.55f);
                    return d <= 9 ? lit : DigArtMath.Mix(lit, Rock, d <= 16 ? 0.4f : 0.65f);
                }
                return d <= 9 ? Bright(px) : DigArtMath.Mix(px, Rock, d <= 16 ? 0.5f : 0.7f);
            }

            bool edge = c.Cell(x - 1, y) != cell || c.Cell(x + 1, y) != cell || c.Cell(x, y - 1) != cell || c.Cell(x, y + 1) != cell;
            Color main = ore.Main, light = ore.Light, dark = ore.Dark;

            Color color = edge ? dark : ((h % 5) == 0 ? light : main);
            if (d <= 9)
                return color;
            // Buried: a dim glimmer so veins can be found but don't shout.
            return (h % 3) == 0 ? DigArtMath.Mix(color, Rock, 0.55f) : DigArtMath.Mix(dark, Rock, 0.78f);
        }

        // ---------------- fossils (inside rock only, dim) ----------------

        private static readonly string[][] Fossils =
        {
            new[] { ".#...#.", "#######", ".#...#." },          // bone
            new[] { ".###.", "#.#.#", "#####", ".#.#." },        // skull
            new[] { "#.#.#.#", "#######", "#.#.#.#" },           // ribs
            new[] { "..##.", ".#..#", "#..#.", "#.#..", ".#..." }, // ammonite curl
        };

        private static bool Fossil(in DigShadeContext c, int x, int y, out Color color)
        {
            color = default;
            const int Block = 15;
            int bx = x / Block, by = y / Block;
            int hh = DigArtMath.Hash(bx, by, c.Seed + 101);
            if ((hh % 9) != 0) return false;
            var shape = Fossils[(hh >> 3) % Fossils.Length];
            int ox = bx * Block + 2 + ((hh >> 6) % 6), oy = by * Block + 2 + ((hh >> 9) % 8);
            int lx = x - ox, ly = y - oy;
            if (ly < 0 || ly >= shape.Length || lx < 0 || lx >= shape[ly].Length || shape[ly][lx] != '#') return false;
            color = ((hh >> 12) & 1) == 0 ? new Color(118, 108, 98) : new Color(132, 120, 104);
            return true;
        }
    }

    public enum PropSet { Topsoil, Caverns, Deep }

    /// <summary>
    /// Rim props for CARVED, computed per air cell from the cells around it (so they vanish when their rock is dug).
    /// Hanging props grow down from a plain-rock ceiling (roots, moss, stalactites, shards), standing props up from a
    /// plain-rock floor (grass, flowers, mushrooms, stalagmites, crystal clusters). Reads at most
    /// <see cref="ReadRadius"/> cells away.
    /// </summary>
    public static class DigCarvedProps
    {
        public const int ReadRadius = 7;
        private const int MaxHang = 6;
        private const int MaxStand = 4;

        public static bool IsPlainRock(DigCellType cell) =>
            cell == DigCellType.Dirt || cell == DigCellType.Stone || cell == DigCellType.Rock ||
            cell == DigCellType.Andesite || cell == DigCellType.Diorite || cell == DigCellType.Granite;

        private static int CeilingAbove(in DigShadeContext c, int x, int y)
        {
            for (int k = 1; k <= MaxHang; k++)
            {
                var cell = c.Cell(x, y - k);
                if (cell != DigCellType.Empty) return IsPlainRock(cell) ? k : -1;
            }
            return -1;
        }

        private static int FloorBelow(in DigShadeContext c, int x, int y)
        {
            for (int k = 1; k <= MaxStand; k++)
            {
                var cell = c.Cell(x, y + k);
                if (cell != DigCellType.Empty) return IsPlainRock(cell) ? k : -1;
            }
            return -1;
        }

        /// <summary>Hanging prop pixel at air cell (x, y).</summary>
        public static bool TryHanging(in DigShadeContext c, Color a, Color b, Color tip, Color glow, PropSet set, int x, int y, out Color color)
        {
            color = default;
            int k = CeilingAbove(c, x, y);
            if (k < 0) return false;
            int ay = y - k;
            int h = DigArtMath.Hash(x, ay, c.Seed + 211);
            switch (set)
            {
                case PropSet.Topsoil:
                {
                    int kind = h % 6;
                    if (kind == 0) // root
                    {
                        int len = 2 + (h >> 4) % 5;
                        if (k > len) break;
                        color = k == len ? b : ((k + (h >> 8)) % 3 == 0 ? DigArtMath.Shift(a, -18) : a);
                        if (k == len) color = DigArtMath.Mix(a, b, 0.4f);
                        return true;
                    }
                    if (kind == 1) // moss drip
                    {
                        int len = 1 + (h >> 4) % 2;
                        if (k > len) break;
                        color = b;
                        return true;
                    }
                    break;
                }
                case PropSet.Caverns:
                {
                    if (h % 7 == 0)
                    {
                        int len = 3 + (h >> 4) % 4;
                        if (k <= len) { color = k == len ? tip : (k == 1 ? DigArtMath.Shift(a, -10) : a); return true; }
                    }
                    // Base of a neighbour's stalactite.
                    for (int dx = -1; dx <= 1; dx += 2)
                    {
                        int nx = x + dx;
                        if (c.Cell(nx, ay) == DigCellType.Empty || !c.IsAir(nx, ay + 1)) continue;
                        int nh = DigArtMath.Hash(nx, ay, c.Seed + 211);
                        if (nh % 7 != 0) continue;
                        int nlen = 3 + (nh >> 4) % 4;
                        if (k <= System.Math.Max(1, nlen / 3)) { color = DigArtMath.Shift(a, -16); return true; }
                    }
                    break;
                }
                case PropSet.Deep:
                {
                    if (h % 9 == 0) // violet shard
                    {
                        int len = 1 + (h >> 4) % 3;
                        if (k <= len) { color = k == len ? tip : b; return true; }
                    }
                    else if (h % 6 == 1) // obsidian drip
                    {
                        if (k <= 1 + (h >> 4) % 2) { color = a; return true; }
                    }
                    break;
                }
            }
            return false;
        }

        /// <summary>Standing prop pixel at air cell (x, y).</summary>
        public static bool TryStanding(in DigShadeContext c, Color a, Color b, Color glow, Color glowAlt, PropSet set, int x, int y, out Color color)
        {
            color = default;
            int k = FloorBelow(c, x, y);
            if (k < 0) return false;
            int fy = y + k;
            int h = DigArtMath.Hash(x, fy, c.Seed + 307);
            switch (set)
            {
                case PropSet.Topsoil:
                {
                    if (h % 3 == 0) // grass tuft
                    {
                        int height = 1 + (h >> 4) % 2;
                        if (k <= height) { color = (h >> 6) % 3 == 0 ? DigArtMath.Shift(b, 30) : b; return true; }
                    }
                    else if (h % 41 == 1) // flower
                    {
                        if (k == 1) { color = b; return true; }
                        if (k == 2) { color = glow; return true; }
                    }
                    else if (h % 13 == 2 && k == 1) // pebble
                    {
                        color = DigArtMath.Shift(a, -20);
                        return true;
                    }
                    break;
                }
                case PropSet.Caverns:
                {
                    if (IsMushroom(h))
                    {
                        if (k <= 2) { color = b; return true; }
                        if (k == 3) { color = ((h >> 5) & 1) == 0 ? glow : glowAlt; return true; }
                    }
                    else if (h % 9 == 1) // stalagmite
                    {
                        int height = 1 + (h >> 4) % 3;
                        if (k <= height) { color = k == height ? DigArtMath.Shift(a, 30) : a; return true; }
                    }
                    // Cap of a neighbour's mushroom.
                    if (k == 3)
                        for (int dx = -1; dx <= 1; dx += 2)
                        {
                            int nx = x + dx;
                            if (c.Cell(nx, fy) == DigCellType.Empty || !c.IsAir(nx, fy - 1) || !c.IsAir(nx, fy - 2) || !c.IsAir(nx, fy - 3)) continue;
                            int nh = DigArtMath.Hash(nx, fy, c.Seed + 307);
                            if (!IsMushroom(nh)) continue;
                            color = DigArtMath.Mix(((nh >> 5) & 1) == 0 ? glow : glowAlt, Color.Black, 0.25f);
                            return true;
                        }
                    break;
                }
                case PropSet.Deep:
                {
                    if (h % 8 == 0) // crystal cluster centre
                    {
                        int height = 2 + (h >> 4) % 3;
                        if (k <= height) { color = k == height ? Color.Lerp(b, Color.White, 0.55f) : b; return true; }
                    }
                    else if (h % 10 == 3 && k == 1) // ember coal
                    {
                        color = glow;
                        return true;
                    }
                    for (int dx = -1; dx <= 1; dx += 2)
                    {
                        int nx = x + dx;
                        if (c.Cell(nx, fy) == DigCellType.Empty || !c.IsAir(nx, fy - 1)) continue;
                        int nh = DigArtMath.Hash(nx, fy, c.Seed + 307);
                        if (nh % 8 != 0) continue;
                        if (k <= 1 + (nh >> 7) % 2) { color = DigArtMath.Shift(b, -40); return true; }
                    }
                    break;
                }
            }
            return false;
        }

        private static bool IsMushroom(int h) => h % 13 == 0;

        /// <summary>Tip of a stalactite hanging from the ceiling cell at (x, ceilingY), or -1 (drips fall from these).</summary>
        public static int StalactiteTip(in DigShadeContext c, int x, int ceilingY)
        {
            if (!IsPlainRock(c.Cell(x, ceilingY))) return -1;
            int h = DigArtMath.Hash(x, ceilingY, c.Seed + 211);
            if (h % 7 != 0) return -1;
            int len = 3 + (h >> 4) % 4;
            for (int k = 1; k <= len; k++) if (!c.IsAir(x, ceilingY + k)) return -1;
            return ceilingY + len;
        }
    }
}
