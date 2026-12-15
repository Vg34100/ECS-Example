using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// The hand-drawn back-wall tiles (Content/Dig/Art/backwalls.aseprite): 3 columns (TOPSOIL, CAVERNS, DEEP) x 3 rows
    /// (variant A rock face, B worked mine, C strata) of 32x32 tileable tiles. Per tile, the colours that cover at least
    /// <see cref="BaseToneMinPixels"/> pixels are its base tones; anything rarer is a feature (roots, moss, glowing seams,
    /// fossils, crystals, veins), which <see cref="DigBackWalls"/> shows only in some 32x32 blocks so it doesn't repeat
    /// on a visible grid. Pure data (no GPU types): tests can build one from any pixel array.
    /// </summary>
    public sealed class DigBackWallSheet
    {
        public const int Tile = 32, Columns = 3, Rows = 3, BaseToneMinPixels = 32;

        private readonly Color[] _pixels;
        private readonly int _width;
        private readonly bool[][] _feature = new bool[Columns * Rows][];
        private readonly Color[][] _rowBase = new Color[Columns * Rows][];

        public DigBackWallSheet(Color[] pixels, int width)
        {
            if (pixels == null || width < Tile * Columns || pixels.Length < width * Tile * Rows)
                throw new ArgumentException("back wall sheet must be at least 96x96");
            _pixels = pixels;
            _width = width;
            for (int v = 0; v < Rows; v++)
                for (int b = 0; b < Columns; b++)
                {
                    int t = v * Columns + b;
                    var counts = new Dictionary<uint, int>();
                    for (int y = 0; y < Tile; y++)
                        for (int x = 0; x < Tile; x++)
                        {
                            uint key = Raw(v, b, x, y).PackedValue;
                            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                        }
                    _feature[t] = new bool[Tile * Tile];
                    _rowBase[t] = new Color[Tile];
                    for (int y = 0; y < Tile; y++)
                    {
                        var row = new Dictionary<uint, int>();
                        for (int x = 0; x < Tile; x++)
                        {
                            var c = Raw(v, b, x, y);
                            _feature[t][y * Tile + x] = counts[c.PackedValue] < BaseToneMinPixels;
                            row[c.PackedValue] = row.TryGetValue(c.PackedValue, out int n) ? n + 1 : 1;
                        }
                        _rowBase[t][y] = new Color(row.OrderByDescending(kv => kv.Value).First().Key);
                    }
                }
        }

        private Color Raw(int variant, int biome, int lx, int ly) => _pixels[(variant * Tile + ly) * _width + biome * Tile + lx];

        /// <summary>Tile pixel; with <paramref name="features"/> false a feature pixel becomes its row's main tone.</summary>
        public Color At(DigBackWallVariant variant, int biome, int lx, int ly, bool features)
        {
            int v = (int)variant;
            if (!features && _feature[v * Columns + biome][ly * Tile + lx]) return _rowBase[v * Columns + biome][ly];
            return Raw(v, biome, lx, ly);
        }

        public bool IsFeature(DigBackWallVariant variant, int biome, int lx, int ly) => _feature[(int)variant * Columns + biome][ly * Tile + lx];
    }

    /// <summary>
    /// The back wall behind the miner (2026-12-15, replaces the bg:off|A|B|C far-layer prototype): air cells under the
    /// surface show a hand-drawn tile (<see cref="DigBackWallSheet"/>) of the chosen variant (scenario backwall:A|B|C,
    /// dev F12), darker than the foreground rock. Natural cave wall patches show it at full strength, dug tunnels (no
    /// wall patch) a step darker, and it recedes toward the middle of big caves so tunnel edges stay readable. Tiles
    /// are broken up per 32x32 block: A and C mirror and show their features (roots, moss, fossils, crystals, veins)
    /// only in some blocks, C's strata wave; B's timber posts, crossbeams and pipes appear on some block columns/rows
    /// only (each one continuous). The darkness overlay and lamp light draw over it as before. Stone-brick walls (the
    /// cavern slate blocks) and shop planks never use it (<see cref="UsesTexture"/>).
    /// </summary>
    public static class DigBackWalls
    {
        /// <summary>Darkening (toward the biome's inner band colour) of a dug tunnel's back wall vs a natural wall patch,
        /// and the extra darkening in the middle of a big cave.</summary>
        public const float TunnelDarken = 0.1f, FarDarken = 0.3f;

        /// <summary>Brightness lift of the tile art in game (the tiles are drawn in the dark CARVED wall tones; the
        /// darkness overlay sits on top, so they need a little more contrast to read in lamp light).</summary>
        public const float Lift = 1.4f;

        /// <summary>True if an air cell with wall <paramref name="wall"/> in biome column <paramref name="biome"/>
        /// (0 topsoil, 1 caverns, 2 deep) gets the back-wall tile: everything but the cavern slate blocks and shops.</summary>
        public static bool UsesTexture(DigWallType wall, int biome) =>
            wall != DigWallType.Shop && !(biome == 1 && wall != DigWallType.Empty);

        /// <summary>The back wall at air cell (x, y) (<paramref name="d"/> = its distance to rock, <paramref name="patch"/>
        /// = a natural wall patch is there), faded toward <paramref name="shadow"/>.</summary>
        public static Color Shade(DigBackWallSheet sheet, DigBackWallVariant variant, int biome, int seed, int x, int y, int d, bool patch, Color shadow)
        {
            int lx = x & (DigBackWallSheet.Tile - 1);
            int bx = x >> 5;
            bool features;
            int ly;
            switch (variant)
            {
                case DigBackWallVariant.B:
                {
                    ly = y & (DigBackWallSheet.Tile - 1);
                    int by = y >> 5;
                    // Posts on two block columns in three, crossbeams on every other block row, pipes on one row in three.
                    bool post = (DigArtMath.Hash(bx, 0, seed + 811) % 3) != 0;
                    bool beam = (DigArtMath.Hash(0, by, seed + 813) & 1) == 0;
                    bool pipe = (DigArtMath.Hash(1, by, seed + 817) % 3) == 0;
                    if (!beam && ly < 4) ly += 8;
                    if (!pipe && ly >= 16 && ly <= 19) ly -= 8;
                    if (!post && lx < 4) lx += 8;
                    features = true;
                    break;
                }
                case DigBackWallVariant.C:
                {
                    // Strata wave gently across the wall.
                    int wave = (int)MathF.Round((DigArtMath.Noise1(x * 0.045f, seed + 821) - 0.5f) * 10f);
                    int wy = y + wave;
                    ly = wy & (DigBackWallSheet.Tile - 1);
                    int h = DigArtMath.Hash(bx, wy >> 5, seed + 823);
                    if ((h & 1) != 0) lx = DigBackWallSheet.Tile - 1 - lx;
                    features = (h >> 1) % 3 == 0;
                    break;
                }
                default:
                {
                    ly = y & (DigBackWallSheet.Tile - 1);
                    int h = DigArtMath.Hash(bx, y >> 5, seed + 827);
                    if ((h & 1) != 0) lx = DigBackWallSheet.Tile - 1 - lx;
                    features = (h >> 1) % 3 != 0;
                    break;
                }
            }
            var raw = sheet.At(variant, biome, lx, ly, features);
            var px = new Color(Math.Min(255, (int)(raw.R * Lift)), Math.Min(255, (int)(raw.G * Lift)), Math.Min(255, (int)(raw.B * Lift)));
            float far = MathHelper.Clamp((d - 8) / 40f, 0f, 1f);
            return DigArtMath.Mix(px, shadow, (patch ? 0f : TunnelDarken) + FarDarken * far);
        }
    }
}
