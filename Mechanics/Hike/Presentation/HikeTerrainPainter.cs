using System;
using ECS_Base.Mechanics.Hike.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Colors one terrain chunk from the 1 px collision grid (no GPU: tests call it). Round 3 surface detail: per-region
    /// rock, an uneven grass/moss cap with tufts on top, wavy strata with thin seams, darker crevices and inner
    /// corners, a light rim on the upper-left edges, speckles and pebbles, and a cool shift with altitude. Every
    /// random-looking choice is a hash of the pixel/tile position, so the same spot always looks the same. Numbers in
    /// <see cref="HikeLook.Surface"/>. <c>detail = false</c> is the round 2 look (for before/after stills).
    /// </summary>
    public static class HikeTerrainPainter
    {
        public static Color[] Bake(HikeTerrain t, int[] regionOfTile, int cx, int cy, bool detail)
        {
            int size = HikeTerrain.ChunkSize;
            var data = new Color[size * size];
            int x0 = cx * size, y0 = cy * size;
            var px = t.Pixels;
            int w = t.Width, h = t.Height;
            var look = HikeLook.Surface;
            for (int lx = 0; lx < size; lx++)
            {
                int x = x0 + lx;
                if (x >= w) break;
                // Solid run length above the chunk top (capped), so surface bands continue across chunks.
                int depth = 0;
                for (int y = y0 - 1; y >= 0 && y >= y0 - 12; y--) { if ((px[y * w + x] & HikeTerrain.Solid) != 0) depth++; else break; }
                if (depth >= 12) depth = 99;
                // The cap is a little thicker or thinner along the ground (smooth noise per column).
                int cap = look.CapDepth + (int)MathF.Round((MathF.Sin(x * .09f) + MathF.Sin(x * .23f + 2.1f)) * .5f * look.CapWobble);
                for (int ly = 0; ly < size; ly++)
                {
                    int y = y0 + ly;
                    if (y >= h) break;
                    byte f = px[y * w + x];
                    if ((f & HikeTerrain.Solid) == 0)
                    {
                        depth = 0;
                        if ((f & HikeTerrain.OneWay) != 0)
                        {
                            int inTile = y % HikeTerrain.TileSize;
                            data[ly * size + lx] = inTile < 2 ? new Color(206, 160, 104) : inTile >= 5 ? new Color(110, 76, 46) : new Color(160, 116, 72);
                        }
                        else if (detail && f == 0) data[ly * size + lx] = Tuft(t, regionOfTile, x, y);
                        continue;
                    }
                    depth = Math.Min(depth + 1, 99);
                    int tx = x / HikeTerrain.TileSize, ty = y / HikeTerrain.TileSize;
                    var region = HikeContent.Regions[regionOfTile[ty * t.TilesWide + tx]];
                    if (detail)
                    {
                        // Region rock blends across region borders: look the stone region up at a wavy, dithered
                        // offset so the rectangles never show as straight seams.
                        int jx = (int)(MathF.Sin(y * .021f + x * .004f) * 44f + MathF.Sin(y * .093f) * 12f) + (int)(Hash(x, y) % 17) - 8;
                        int jy = (int)(MathF.Sin(x * .017f + 1.7f) * 40f + MathF.Sin(x * .081f) * 10f) + (int)((Hash(x, y) >> 8) % 17) - 8;
                        int rtx = Math.Clamp((x + jx) / HikeTerrain.TileSize, 0, t.TilesWide - 1), rty = Math.Clamp((y + jy) / HikeTerrain.TileSize, 0, t.TilesHigh - 1);
                        var stone = HikeContent.Regions[regionOfTile[rty * t.TilesWide + rtx]];
                        data[ly * size + lx] = Detailed(t, region, stone, x, y, depth, cap, f);
                    }
                    else data[ly * size + lx] = Plain(t, region, x, y, depth, f);
                }
            }
            return data;
        }

        // ------------------------------------------------------------------ round 2 look

        private static Color Plain(HikeTerrain t, HikeRegion region, int x, int y, int depth, byte f)
        {
            var px = t.Pixels; int w = t.Width, h = t.Height;
            int ty = y / HikeTerrain.TileSize;
            var rock = HikeContent.RockAt(ty, t.TilesHigh);
            bool edge = !Solid(px, w, h, x - 1, y) || !Solid(px, w, h, x + 1, y) || !Solid(px, w, h, x, y + 1);
            Color c;
            if ((f & HikeTerrain.Unsafe) != 0) c = Crack(rock, x, y);
            else if (depth <= 3) c = depth == 1 ? HikeShapes.Lighten(region.Top, .18f) : region.Top;
            else if (depth <= 6) c = HikeShapes.Darken(region.Top, .28f);
            else
            {
                int band = (y + (int)(7f * MathF.Sin(x * .019f) + 4f * MathF.Sin(x * .061f + 1.3f))) / 14;
                c = (band % 3) switch { 0 => rock, 1 => HikeShapes.Darken(rock, .06f), _ => HikeShapes.Lighten(rock, .035f) };
            }
            if (edge && depth > 3) c = HikeShapes.Darken(rock, .38f);
            return c;
        }

        private static Color Crack(Color rock, int x, int y)
        {
            var crack = HikeShapes.Lighten(rock, .18f);
            int lx2 = x % HikeTerrain.TileSize, ly2 = y % HikeTerrain.TileSize;
            bool line = (lx2 + ly2 * 2) % 13 == 0 || (lx2 * 3 - ly2 + 64) % 17 == 0 || lx2 == 0 || ly2 == 0;
            return line ? HikeShapes.Darken(rock, .45f) : crack;
        }

        // ------------------------------------------------------------------ round 3 look

        /// <summary>The rock color for a region at a height: the region's own rock over the island's depth ramp, cooler up high.</summary>
        public static Color RegionRock(HikeRegion region, int ty, int tilesHigh)
        {
            var look = HikeLook.Surface;
            var rock = Color.Lerp(HikeContent.RockAt(ty, tilesHigh), region.Rock, look.RegionRockMix);
            float altitude = Math.Clamp(1f - ty / (tilesHigh * .7f), 0f, 1f);
            return Color.Lerp(rock, look.HighRockTint, altitude * altitude * look.AltitudeShift);
        }

        private static Color Detailed(HikeTerrain t, HikeRegion region, HikeRegion stone, int x, int y, int depth, int cap, byte f)
        {
            var look = HikeLook.Surface;
            var px = t.Pixels; int w = t.Width, h = t.Height;
            int ty = y / HikeTerrain.TileSize;
            var rock = RegionRock(stone, ty, t.TilesHigh);
            if ((f & HikeTerrain.Unsafe) != 0) return Crack(rock, x, y);

            uint hash = Hash(x, y);
            bool airL = !Solid(px, w, h, x - 1, y), airR = !Solid(px, w, h, x + 1, y), airD = !Solid(px, w, h, x, y + 1);
            Color c;
            if (depth <= cap)
            {
                // Grass / moss cap: bright lip, then the region's top color with a few darker blades.
                var top = TopColor(region, ty, t.TilesHigh);
                c = depth == 1 ? HikeShapes.Lighten(top, .2f) : depth == 2 ? HikeShapes.Lighten(top, .07f) : top;
                if (depth > 2 && hash % 100 < look.BladeChance) c = HikeShapes.Darken(top, .14f);
                // Moss hangs down a little further in some columns (a ragged lower edge).
                return c;
            }
            if (depth <= cap + look.SoilDepth)
            {
                // Soil under the cap, dithered into the rock at its lower edge.
                var top = TopColor(region, ty, t.TilesHigh);
                var soil = Color.Lerp(HikeShapes.Darken(top, .45f), rock, .45f);
                bool lowerEdge = depth > cap + look.SoilDepth - 2;
                c = lowerEdge && ((x + y) & 1) == 0 ? rock : soil;
                if (depth == cap + 1) c = HikeShapes.Darken(top, .3f);
            }
            else
            {
                // Wavy strata with a thin darker seam between some bands.
                int wave = (int)(7f * MathF.Sin(x * .019f) + 4f * MathF.Sin(x * .061f + 1.3f));
                int yy = y + wave;
                int band = yy / look.StrataHeight;
                int inBand = yy - band * look.StrataHeight;
                c = (band % 3) switch { 0 => rock, 1 => HikeShapes.Darken(rock, .07f), _ => HikeShapes.Lighten(rock, .045f) };
                if (inBand == 0 && band % 2 == 0) c = HikeShapes.Darken(rock, .16f);
                // Pebbles: one small stone in some 10x8 cells.
                int cellX = x / 10, cellY = y / 8;
                uint ch = Hash(cellX, cellY + 7777);
                if (ch % 100 < look.PebbleChance)
                {
                    int pxIn = (int)(ch >> 8) % 7, pyIn = (int)(ch >> 12) % 5;
                    int dx = x - cellX * 10 - pxIn, dy = y - cellY * 8 - pyIn;
                    if (dx >= 0 && dx < 3 && dy >= 0 && dy < 2) c = dy == 0 ? HikeShapes.Lighten(rock, .2f) : HikeShapes.Darken(rock, .22f);
                }
                // Speckles.
                uint sp = hash % 1000;
                if (sp < look.SpeckleLight) c = HikeShapes.Lighten(c, .12f);
                else if (sp < look.SpeckleLight + look.SpeckleDark) c = HikeShapes.Darken(c, .14f);
            }

            // Crevices and inner corners: air on two sides within a couple of pixels reads as a shadowed fold.
            int airNear = (Solid(px, w, h, x - 3, y) ? 0 : 1) + (Solid(px, w, h, x + 3, y) ? 0 : 1) + (Solid(px, w, h, x, y + 3) ? 0 : 1)
                + (Solid(px, w, h, x - 2, y - 2) ? 0 : 1) + (Solid(px, w, h, x + 2, y - 2) ? 0 : 1);
            if (depth > cap && airNear >= 2) c = HikeShapes.Darken(c, look.CreviceDarken);

            // Edges: a light rim where the light comes from (upper left), shadow on the right and underside.
            if (depth > cap)
            {
                if (airL || !Solid(px, w, h, x - 1, y - 1)) c = HikeShapes.Lighten(rock, look.EdgeLight);
                else if (airR || airD) c = HikeShapes.Darken(rock, .4f);
                else if (!Solid(px, w, h, x + 2, y) || !Solid(px, w, h, x, y + 2)) c = HikeShapes.Darken(c, .2f);
            }
            return c;
        }

        private static Color TopColor(HikeRegion region, int ty, int tilesHigh)
        {
            var look = HikeLook.Surface;
            // Lowland grass is a touch warmer, high ground a touch cooler.
            float altitude = Math.Clamp(1f - ty / (tilesHigh * .7f), 0f, 1f);
            var warm = Color.Lerp(region.Top, look.LowTopTint, (1f - altitude) * look.TopWarmth);
            return Color.Lerp(warm, look.HighRockTint, altitude * altitude * look.AltitudeShift * .5f);
        }

        /// <summary>Grass tufts and moss blades just above open ground (air pixels), a few pixels tall, by column hash.</summary>
        private static Color Tuft(HikeTerrain t, int[] regionOfTile, int x, int y)
        {
            var look = HikeLook.Surface;
            var px = t.Pixels; int w = t.Width, h = t.Height;
            uint col = Hash(x, 991);
            if (col % 100 >= look.TuftChance) return Color.Transparent;
            int height = 1 + (int)((col >> 9) % (uint)look.TuftHeight);
            for (int k = 1; k <= height; k++)
            {
                int yy = y + k;
                if (yy >= h) return Color.Transparent;
                if ((px[yy * w + x] & HikeTerrain.Solid) != 0)
                {
                    // Only on real ground: open air above, solid for a while below (not on thin ledges' undersides).
                    if (!Solid(px, w, h, x, yy + 3) || (px[yy * w + x] & HikeTerrain.Unsafe) != 0) return Color.Transparent;
                    int tx = x / HikeTerrain.TileSize, ty = yy / HikeTerrain.TileSize;
                    var region = HikeContent.Regions[regionOfTile[ty * t.TilesWide + tx]];
                    var top = TopColor(region, ty, t.TilesHigh);
                    return k == height ? HikeShapes.Lighten(top, .28f) : HikeShapes.Lighten(top, .12f);
                }
                if ((px[yy * w + x] & ~HikeTerrain.Solid) != 0) return Color.Transparent;
            }
            return Color.Transparent;
        }

        private static bool Solid(byte[] px, int w, int h, int x, int y) => x < 0 || x >= w || y >= h || (y >= 0 && (px[y * w + x] & HikeTerrain.Solid) != 0);

        /// <summary>A small integer hash of a position (deterministic detail).</summary>
        public static uint Hash(int x, int y)
        {
            unchecked
            {
                uint hsh = (uint)x * 374761393u + (uint)y * 668265263u;
                hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
                return hsh ^ (hsh >> 16);
            }
        }
    }
}
