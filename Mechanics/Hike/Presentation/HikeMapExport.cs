using System;
using System.Collections.Generic;
using System.IO;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.MapExport.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Draws the whole island to PNGs for planning (<c>ECS-Base.exe hike --export-map &lt;dir&gt;</c>): terrain in region
    /// colors, region names, campfires, NPCs, gear and errand items, sunseeds, coins, critters and the gear gates.
    /// A second file adds a one-screen rectangle at the start for scale.
    /// </summary>
    public static class HikeMapExport
    {
        /// <summary>Output pixels per tile.</summary>
        public const int Scale = 8;

        public static string[] Write(string directory)
        {
            var terrain = HikeTerrain.CreateIsland();
            var map = Draw(terrain);
            Directory.CreateDirectory(directory);
            string whole = Path.Combine(directory, "highpine-map.png");
            PngWriter.Write(map, whole);

            string screens = Path.Combine(directory, "highpine-screens.png");
            PngWriter.Write(DrawScreens(terrain, map), screens);

            ScreenRectangle(map, terrain);
            string scaled = Path.Combine(directory, "highpine-map-screen.png");
            PngWriter.Write(map, scaled);
            return new[] { whole, scaled, screens };
        }

        /// <summary>Screen counts from the generator's screen check (<see cref="HikeWorldMap.Screens"/>).</summary>
        public static (int Reachable, int Busy, int CoinsOnly, int Empty) ScreenCounts()
        {
            int reach = 0, busy = 0, coins = 0, empty = 0;
            foreach (var row in HikeWorldMap.Screens)
                foreach (char c in row)
                {
                    if (c == ' ') continue;
                    reach++;
                    if (c == '0') empty++;
                    else if (c == 'c') coins++;
                    else busy++;
                }
            return (reach, busy, coins, empty);
        }

        /// <summary>
        /// The map with one box per screen (what the camera shows at zoom 2): green = something to do, yellow = coins
        /// only, red = nothing, dark = can't be reached. The letter in the corner is the main thing on the screen.
        /// </summary>
        public static CpuImage DrawScreens(HikeTerrain t, CpuImage map = null)
        {
            const int header = 64;
            map ??= Draw(t);
            var img = new CpuImage(map.Width, map.Height, Color.Black);
            img.Paste(map, 0, 0);
            img.FillRect(0, 0, img.Width, header, new Color(20, 26, 36));
            float sw = HikeWorldMap.ScreenTilesWide * Scale, sh = HikeWorldMap.ScreenTilesHigh * Scale;
            for (int r = 0; r < HikeWorldMap.Screens.Length; r++)
                for (int c = 0; c < HikeWorldMap.Screens[r].Length; c++)
                {
                    char k = HikeWorldMap.Screens[r][c];
                    var tint = k switch
                    {
                        ' ' => new Color(10, 12, 20, 150),
                        '0' => new Color(230, 50, 60, 110),
                        'c' => new Color(240, 190, 40, 100),
                        _ => new Color(60, 200, 110, 70),
                    };
                    int x0 = (int)(c * sw), y0 = (int)(r * sh) + header, x1 = (int)((c + 1) * sw), y1 = (int)((r + 1) * sh) + header;
                    for (int y = y0; y < Math.Min(y1, img.Height); y++)
                        for (int x = x0; x < Math.Min(x1, img.Width); x++) img.Blend(x, y, tint);
                    img.Frame(x0, y0, x1 - x0, y1 - y0, 1, new Color(230, 236, 250, 120));
                    if (k != ' ' && k != '0' && k != 'c') img.Text(k.ToString().ToUpperInvariant(), x0 + 4, y0 + 4, 2, Color.White, new Color(0, 0, 0, 160));
                }
            var (reach, busy, coins, empty) = ScreenCounts();
            img.Text($"HIGHPINE  1 BOX = 1 SCREEN  {reach} REACHABLE  GREEN {busy} SOMETHING TO DO  YELLOW {coins} COINS ONLY  RED {empty} EMPTY",
                16, 14, 3, new Color(255, 236, 190), new Color(0, 0, 0, 150));
            img.Text("LETTER = MAIN THING: F CAMPFIRE  N NPC  S SECRET OR COLLECTIBLE  J MOVEMENT CHALLENGE  E CRITTER  L LANDMARK OR LOOKOUT",
                16, 44, 1, Color.White);
            return img;
        }

        public static CpuImage Draw(HikeTerrain t)
        {
            const int header = 64;
            var img = new CpuImage(t.TilesWide * Scale, t.TilesHigh * Scale + header, new Color(20, 26, 36));
            int step = HikeTerrain.TileSize / Scale;
            int ow = t.TilesWide * Scale, oh = t.TilesHigh * Scale;
            var px = t.Pixels;

            bool SolidAt(int ox, int oy)
            {
                if (ox < 0 || ox >= ow || oy >= oh) return true;
                if (oy < 0) return false;
                return (px[(oy * step + step / 2) * t.Width + ox * step + step / 2] & HikeTerrain.Solid) != 0;
            }

            for (int oy = 0; oy < oh; oy++)
                for (int ox = 0; ox < ow; ox++)
                {
                    int wx = ox * step + step / 2, wy = oy * step + step / 2;
                    byte f = px[wy * t.Width + wx];
                    int tx = ox / Scale, ty = oy / Scale;
                    var region = HikeContent.RegionAt(tx, ty);
                    var tile = t.TileAt(tx, ty);
                    Color c;
                    if ((f & HikeTerrain.Solid) != 0)
                    {
                        int depth = 0;
                        while (depth < 4 && SolidAt(ox, oy - depth - 1)) depth++;
                        bool edge = !SolidAt(ox - 1, oy) || !SolidAt(ox + 1, oy) || !SolidAt(ox, oy + 1);
                        if (tile == HikeTile.CrackFloor || tile == HikeTile.CrackWall)
                        {
                            int lx = ox % Scale, ly = oy % Scale;
                            c = (lx + ly) % 4 == 0 ? new Color(120, 80, 50) : new Color(226, 190, 130);
                        }
                        else if (depth < 2) c = region.Top;
                        else if (depth < 4) c = HikeShapes.Darken(region.Top, .25f);
                        else { var rock = HikeContent.RockAt(ty, t.TilesHigh); c = edge ? HikeShapes.Darken(rock, .35f) : rock; }
                    }
                    else if ((f & HikeTerrain.Water) != 0) c = t.IsCovered(tx, ty) ? new Color(36, 84, 140) : new Color(64, 140, 206);
                    else if ((f & HikeTerrain.OneWay) != 0) c = new Color(176, 124, 74);
                    else if ((f & HikeTerrain.Hazard) != 0) c = new Color(170, 50, 60);
                    else if (t.IsCovered(tx, ty)) c = HikeShapes.Lighten(Color.Lerp(HikeContent.RockAt(ty, t.TilesHigh), region.Back, .5f), .05f);
                    else
                    {
                        float k = oy / (float)oh;
                        c = Color.Lerp(new Color(118, 166, 214), new Color(196, 222, 238), k);
                        if ((f & HikeTerrain.Updraft) != 0 && (oy / 3 + ox) % 6 == 0) c = new Color(236, 246, 255);
                    }
                    img.Set(ox, oy + header, c);
                }

            // Region names at the middle of each region's walkable ground.
            var labeled = new HashSet<string>();
            foreach (var region in HikeContent.Regions)
            {
                // Small filler rectangles reuse a name: label only the first (main) one.
                if (region.Name == "HIGHPINE" || !labeled.Add(region.Name)) continue;
                long sx = 0, sy = 0, n = 0;
                for (int ty = region.Tiles.Top; ty < region.Tiles.Bottom; ty++)
                    for (int tx = region.Tiles.Left; tx < region.Tiles.Right; tx++)
                    {
                        if (HikeContent.RegionAt(tx, ty) != region) continue;
                        if (HikeLegend.IsSolidTile(t.TileAt(tx, ty)) || !HikeLegend.IsSolidTile(t.TileAt(tx, ty + 1))) continue;
                        sx += tx; sy += ty; n++;
                    }
                if (n == 0) continue;
                int lx = (int)(sx / n) * Scale + Scale / 2, ly = (int)(sy / n) * Scale + header - 46;
                img.LabelAvoiding(region.Name, lx, ly, 3, new Color(255, 248, 230), new Color(10, 14, 22, 160));
            }

            // Markers.
            var shadow = new Color(0, 0, 0, 150);
            var plate = new Color(16, 20, 30, 190);
            foreach (var m in t.Markers)
            {
                float cx = m.Tile.X * Scale + Scale / 2f, cy = m.Tile.Y * Scale + Scale / 2f + header;
                int ix = (int)cx, iy = (int)cy;
                switch (m.Kind)
                {
                    case HikeMarker.Coin: img.FillCircle(cx, cy, 1.8f, new Color(255, 214, 70)); break;
                    case HikeMarker.Seed:
                        img.FillCircle(cx, cy, 5f, new Color(200, 110, 30));
                        img.FillCircle(cx, cy, 3.4f, new Color(255, 214, 70));
                        img.LabelAvoiding("SEED", ix, iy - 16, 1, new Color(255, 214, 70), plate);
                        break;
                    case HikeMarker.Bench:
                        img.FillTriangleUp(cx, cy + 4, 9, 11, new Color(255, 140, 50));
                        img.FillTriangleUp(cx, cy + 4, 4, 6, new Color(255, 230, 120));
                        break;
                    case HikeMarker.Npc:
                    {
                        var npc = HikeContent.Npc(HikeLegend.NpcId(m.Char));
                        img.FillCircle(cx, cy, 6.5f, Color.White);
                        img.FillCircle(cx, cy, 5f, npc.Body);
                        img.LabelAvoiding(npc.Name, ix, iy - 22, 2, Color.White, plate);
                        break;
                    }
                    case HikeMarker.Beetle: case HikeMarker.Hopper: case HikeMarker.Moth: case HikeMarker.Crab:
                        img.FillCircle(cx, cy, 2.5f, new Color(60, 40, 50));
                        break;
                    case HikeMarker.Spawn: img.LabelAvoiding("START", ix, iy - 20, 2, new Color(255, 230, 150), plate); break;
                    case HikeMarker.Summit:
                        img.FillRect(ix, iy - 14, 2, 18, new Color(80, 60, 50));
                        img.FillRect(ix + 2, iy - 14, 10, 6, new Color(214, 58, 48));
                        img.LabelAvoiding("SUMMIT", ix, iy - 32, 2, new Color(255, 120, 100), plate);
                        break;
                    case HikeMarker.RaceFinish:
                        img.FillRect(ix, iy - 12, 2, 16, new Color(80, 60, 50));
                        img.FillRect(ix + 2, iy - 12, 9, 6, new Color(240, 200, 60));
                        img.LabelAvoiding("RACE FLAG", ix, iy - 28, 1, new Color(240, 200, 60), plate);
                        break;
                    case HikeMarker.Sign: img.FillRect(ix - 4, iy - 4, 8, 6, new Color(170, 120, 70)); break;
                    case HikeMarker.Spool: Item(img, cx, cy, new Color(150, 90, 190), "SPOOL", plate); break;
                    case HikeMarker.Kite: Item(img, cx, cy, new Color(230, 70, 70), "KITE", plate); break;
                    case HikeMarker.Charm: Item(img, cx, cy, new Color(120, 220, 250), "GUST CHARM", plate); break;
                    case HikeMarker.Bell: Item(img, cx, cy, new Color(214, 170, 60), "BELL", plate); break;
                    case HikeMarker.Bee: Item(img, cx, cy, new Color(246, 196, 50), "BEE", plate); break;
                    case HikeMarker.Cache: img.FillRect(ix - 3, iy - 2, 7, 5, new Color(200, 150, 70)); break;
                    case HikeMarker.Fossil: Item(img, cx, cy, new Color(226, 214, 186), "FOSSIL", plate); break;
                    case HikeMarker.Lens: Item(img, cx, cy, new Color(170, 220, 250), "LENS", plate); break;
                    case HikeMarker.Lantern: img.FillCircle(cx, cy, 3.5f, new Color(150, 255, 200)); break;
                    case HikeMarker.Cairn:
                        img.FillTriangleUp(cx, cy + 4, 9, 10, new Color(210, 206, 196));
                        img.LabelAvoiding("CAIRN", ix, iy - 18, 1, new Color(230, 226, 210), plate);
                        break;
                    case HikeMarker.Lookout:
                        img.FillRect(ix - 5, iy - 2, 11, 3, new Color(170, 120, 80));
                        img.LabelAvoiding("LOOKOUT", ix, iy - 18, 1, new Color(250, 220, 160), plate);
                        break;
                    case HikeMarker.Landmark:
                        img.FillCircle(cx, cy, 5f, new Color(255, 248, 230));
                        img.FillCircle(cx, cy, 3f, new Color(120, 100, 80));
                        img.LabelAvoiding(HikeContent.LandmarkName(m), ix, iy - 20, 1, new Color(255, 248, 230), plate);
                        break;
                }
            }

            // Gates: label each group of cracked tiles and each updraft once.
            var seen = new HashSet<Point>();
            for (int ty = 0; ty < t.TilesHigh; ty++)
                for (int tx = 0; tx < t.TilesWide; tx++)
                {
                    var tile = t.TileAt(tx, ty);
                    if (seen.Contains(new Point(tx, ty))) continue;
                    string label = tile switch
                    {
                        HikeTile.CrackFloor => "SLAM",
                        HikeTile.CrackWall => "DASH",
                        HikeTile.Updraft => "UPDRAFT",
                        _ => null,
                    };
                    if (label == null) continue;
                    var group = Flood(t, tx, ty, tile, seen);
                    var at = group[group.Count / 2];
                    int lx = at.X * Scale + Scale / 2, ly = at.Y * Scale + header;
                    if (tile == HikeTile.Updraft) ly = group[0].Y * Scale + header + 10;
                    img.LabelAvoiding(label, lx, ly - 14, 1, new Color(255, 236, 190), plate);
                }
            foreach (var (name, tile) in HikeWorldMap.Spots)
                if (name == "chimney")
                    img.LabelAvoiding($"CHIMNEY ({HikeTuning.SummitSegments} STAMINA)", tile.X * Scale + Scale / 2 + 40, tile.Y * Scale + header - 60, 1, new Color(255, 236, 190), plate);

            // Title and legend.
            img.Text($"HIGHPINE  WHOLE ISLAND  {t.TilesWide} X {t.TilesHigh} TILES  ({t.TilesWide * HikeTerrain.TileSize / 640f:0.#} X {t.TilesHigh * HikeTerrain.TileSize / 360f:0.#} SCREENS)",
                16, 14, 3, new Color(255, 236, 190), shadow);
            int lgx = 16, lgy = 44;
            void Key(Color c, string text) { img.FillRect(lgx, lgy, 10, 10, c); img.Text(text, lgx + 14, lgy + 2, 1, Color.White); lgx += 20 + PixelFont5x7.Width(text, 1) + 14; }
            Key(new Color(255, 140, 50), "CAMPFIRE");
            Key(Color.White, "NPC");
            Key(new Color(255, 214, 70), "SUNSEED / COIN");
            Key(new Color(150, 90, 190), "ERRAND ITEM");
            Key(new Color(226, 190, 130), "CRACKED (SLAM / DASH)");
            Key(new Color(64, 140, 206), "WATER (GOGGLES)");
            Key(new Color(236, 246, 255), "UPDRAFT (CAPE)");
            Key(new Color(176, 124, 74), "LADDER / LEDGE");
            Key(new Color(60, 40, 50), "CRITTER");
            return img;
        }

        private static void Item(CpuImage img, float cx, float cy, Color color, string label, Color plate)
        {
            img.FillCircle(cx, cy, 6f, Color.White);
            img.FillCircle(cx, cy, 4.5f, color);
            img.LabelAvoiding(label, (int)cx, (int)cy - 20, 1, color, plate);
        }

        private static List<Point> Flood(HikeTerrain t, int x, int y, HikeTile kind, HashSet<Point> seen)
        {
            var list = new List<Point>();
            var stack = new Stack<Point>();
            stack.Push(new Point(x, y));
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                if (p.X < 0 || p.Y < 0 || p.X >= t.TilesWide || p.Y >= t.TilesHigh) continue;
                if (seen.Contains(p) || t.TileAt(p.X, p.Y) != kind) continue;
                seen.Add(p);
                list.Add(p);
                stack.Push(new Point(p.X + 1, p.Y)); stack.Push(new Point(p.X - 1, p.Y));
                stack.Push(new Point(p.X, p.Y + 1)); stack.Push(new Point(p.X, p.Y - 1));
            }
            list.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            return list;
        }

        /// <summary>A one-screen rectangle (1280 x 720 at zoom 2 = 20 x 11 tiles) around the start, for scale.</summary>
        public static void ScreenRectangle(CpuImage img, HikeTerrain t)
        {
            const int header = 64;
            Point start = Point.Zero;
            foreach (var m in t.Markers) if (m.Kind == HikeMarker.Spawn) start = m.Tile;
            int w = (int)(1280f / HikeTuning.Zoom / HikeTerrain.TileSize * Scale), h = (int)(720f / HikeTuning.Zoom / HikeTerrain.TileSize * Scale);
            int x = start.X * Scale - w / 2, y = start.Y * Scale - h / 2 + header;
            x = Math.Clamp(x, 0, img.Width - w);
            img.Frame(x - 1, y - 1, w + 2, h + 2, 1, Color.Black);
            img.Frame(x, y, w, h, 3, Color.White);
            img.LabelAvoiding("ONE SCREEN", x + w / 2, y - 22, 2, Color.White, new Color(10, 14, 22, 200));
        }
    }
}
