using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeTile : byte
    {
        Air, Rock, SlopeUp, SlopeDown, GentleUpLow, GentleUpHigh, GentleDownHigh, GentleDownLow,
        OneWay, CrackFloor, CrackWall, Water, Updraft, Bramble,
        /// <summary>Round 4: a barred gate (solid until the gate key opens it).</summary>
        Gate,
    }

    public enum HikeMarker : byte
    {
        None, Spawn, Bench, Coin, Seed, Npc, Beetle, Hopper, Moth, Crab, Spool, Kite, Charm, RaceFinish, Summit, Sign, Bell, Bee,
        // Round 3.
        Cairn, Lookout, Cache, Fossil, Lens, Lantern, Landmark,
        // Round 4 (lead): night-only moonpetal, barred gate (opened by the gate key; a solid tile until then).
        Moonpetal, Gate,
        // Round 4 (lead): summit trail checkpoint stone (refills stamina, names the next stage).
        Checkpoint,
        // Round 4 (creatures helper): enemies, then obstacles (chars in HikeLegend.Round4Marker).
        Swift, PillBug, WallSnail, Bat, Jelly, Wisp, Icicle, CrumbleLedge, LogRoller, GustVent, PuffMushroom,
        // Round 4 (fishing helper).
        FishingSpot,
    }

    public readonly struct HikeMarkerSpot
    {
        public readonly HikeMarker Kind;
        public readonly char Char;
        public readonly Point Tile;
        public HikeMarkerSpot(HikeMarker kind, char c, Point tile) { Kind = kind; Char = c; Tile = tile; }
        /// <summary>Stable id for saves ("c:12,49").</summary>
        public string Id => $"{Char}:{Tile.X},{Tile.Y}";
        /// <summary>Bottom-center of the tile in world pixels (where things stand).</summary>
        public Vector2 Foot => new Vector2(Tile.X * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f, (Tile.Y + 1) * HikeTerrain.TileSize);
        public Vector2 Center => new Vector2(Tile.X * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f, Tile.Y * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f);
    }

    /// <summary>
    /// Characters of <see cref="HikeWorldMap"/>. Terrain: '.' air, '#' rock, '/' and '\' 45 degree slopes, 'u' 'U' gentle
    /// rise (low, high half), 'v' 'V' gentle fall (high, low half), '=' one-way ledge, 'x' cracked floor (POUND breaks),
    /// 'X' cracked wall (DASH breaks), '~' water, '^' updraft, '*' brambles. Markers (on air unless noted):
    /// 'S' spawn, 'B' campfire, 'c' coin, 'o' coin in water, 'e' sunseed, '1'-'9' 'a' 'b' NPCs 1-11
    /// (<see cref="HikeContent.Npcs"/>), 'k' beetle, 'h' hopper, 'm' moth, 'r' shell crab, 'G' lost spool, 'K' lost kite,
    /// 'Q' gust charm, 'L' lost bell, 'y' lost bee, 'F' race finish, 'T' summit, 'i' sign. Round 3: 'j' trail cairn (end of a
    /// movement challenge), 'w' lookout bench, 'n' coin cache, 'f' fossil piece, 'p' lamp lens, 'l' deep lantern,
    /// 'z' landmark (named by region, <see cref="HikeContent.LandmarkName"/>), NPCs 12-16 'A' 'C' 'D' 'E' 'H'.
    /// </summary>
    public static partial class HikeLegend
    {
        public static HikeTile TileOf(char c) => c switch
        {
            '#' => HikeTile.Rock,
            '/' => HikeTile.SlopeUp,
            '\\' => HikeTile.SlopeDown,
            'u' => HikeTile.GentleUpLow,
            'U' => HikeTile.GentleUpHigh,
            'v' => HikeTile.GentleDownHigh,
            'V' => HikeTile.GentleDownLow,
            '=' or 'R' => HikeTile.OneWay,
            'x' => HikeTile.CrackFloor,
            'X' => HikeTile.CrackWall,
            '~' or 'o' or 'J' => HikeTile.Water,
            '^' => HikeTile.Updraft,
            '*' => HikeTile.Bramble,
            '%' => HikeTile.Gate,
            _ => HikeTile.Air,
        };

        public static HikeMarker MarkerOf(char c) => c switch
        {
            'S' => HikeMarker.Spawn,
            'B' => HikeMarker.Bench,
            'c' or 'o' => HikeMarker.Coin,
            'e' => HikeMarker.Seed,
            >= '1' and <= '9' or 'a' or 'b' or 'A' or 'C' or 'D' or 'E' or 'H' or 'M' or '0' or '&' => HikeMarker.Npc,
            'Z' => HikeMarker.Moonpetal,
            '%' => HikeMarker.Gate,
            'Y' => HikeMarker.Checkpoint,
            'j' => HikeMarker.Cairn,
            'w' => HikeMarker.Lookout,
            'n' => HikeMarker.Cache,
            'f' => HikeMarker.Fossil,
            'p' => HikeMarker.Lens,
            'l' => HikeMarker.Lantern,
            'z' => HikeMarker.Landmark,
            'L' => HikeMarker.Bell,
            'y' => HikeMarker.Bee,
            'k' => HikeMarker.Beetle,
            'h' => HikeMarker.Hopper,
            'm' => HikeMarker.Moth,
            'r' => HikeMarker.Crab,
            'G' => HikeMarker.Spool,
            'K' => HikeMarker.Kite,
            'Q' => HikeMarker.Charm,
            'F' => HikeMarker.RaceFinish,
            'T' => HikeMarker.Summit,
            'i' => HikeMarker.Sign,
            'g' => HikeMarker.FishingSpot,
            _ => Round4Marker(c),
        };

        /// <summary>NPC marker chars in id order (id 1 = '1').</summary>
        public const string NpcChars = "123456789abACDEHM0&";

        /// <summary>NPC id of an NPC marker char ('1'-'9' = 1-9, 'a' = 10, 'b' = 11, then 'A' 'C' 'D' 'E' 'H' = 12-16), 0 otherwise.</summary>
        public static int NpcId(char c) => NpcChars.IndexOf(c) + 1;

        public static PixelTileShape ShapeOf(HikeTile tile) => tile switch
        {
            HikeTile.Rock or HikeTile.CrackFloor or HikeTile.CrackWall or HikeTile.Gate => PixelTileShape.Full,
            HikeTile.SlopeUp => PixelTileShape.SlopeUp,
            HikeTile.SlopeDown => PixelTileShape.SlopeDown,
            HikeTile.GentleUpLow => PixelTileShape.GentleUpLow,
            HikeTile.GentleUpHigh => PixelTileShape.GentleUpHigh,
            HikeTile.GentleDownHigh => PixelTileShape.GentleDownHigh,
            HikeTile.GentleDownLow => PixelTileShape.GentleDownLow,
            HikeTile.OneWay => PixelTileShape.TopSlab,
            _ => PixelTileShape.Empty,
        };

        public static bool IsSolidTile(HikeTile tile) => ShapeOf(tile) != PixelTileShape.Empty && tile != HikeTile.OneWay;
    }

    /// <summary>
    /// The island: tile map from <see cref="HikeWorldMap"/> rasterized into a 1 px grid of flags (solid, one-way,
    /// water, updraft, hazard, unsafe). Breaking a cracked tile re-rasterizes its neighbourhood and marks the render
    /// chunk dirty. Outside the map: the sides and bottom are solid, the sky is open.
    /// </summary>
    public sealed partial class HikeTerrain : IPixelCollisionLayer, ISideScrollerEnvironment
    {
        public const int TileSize = 32;
        public const int CornerRadius = 7;
        public const int ChunkSize = 256;
        public const byte Solid = 1, OneWay = 2, Water = 4, Updraft = 8, Hazard = 16, Unsafe = 32;

        public int TilesWide { get; }
        public int TilesHigh { get; }
        public int Width => TilesWide * TileSize;
        public int Height => TilesHigh * TileSize;
        public HikeTile[] Tiles { get; }
        public byte[] Pixels { get; }
        public List<HikeMarkerSpot> Markers { get; } = new List<HikeMarkerSpot>();
        /// <summary>Render chunks (x, y in chunk units) that changed since the renderer last looked.</summary>
        public HashSet<Point> DirtyChunks { get; } = new HashSet<Point>();

        public HikeTerrain(string[] rows)
        {
            TilesHigh = rows.Length;
            int wide = 0;
            foreach (var r in rows) wide = Math.Max(wide, r.Length);
            TilesWide = wide;
            Tiles = new HikeTile[TilesWide * TilesHigh];
            Pixels = new byte[Width * Height];
            for (int ty = 0; ty < TilesHigh; ty++)
                for (int tx = 0; tx < TilesWide; tx++)
                {
                    char c = tx < rows[ty].Length ? rows[ty][tx] : '.';
                    Tiles[ty * TilesWide + tx] = HikeLegend.TileOf(c);
                    var marker = HikeLegend.MarkerOf(c);
                    if (marker != HikeMarker.None) Markers.Add(new HikeMarkerSpot(marker, c, new Point(tx, ty)));
                }
            RasterizeArea(0, 0, TilesWide - 1, TilesHigh - 1);
            CollisionMap = new TileCollisionMap(TilesWide, TilesHigh, TileSize) { PixelLayer = this };
        }

        /// <summary>The shared side-scroller collision map (all tiles empty: every query goes to this terrain's pixels).</summary>
        public TileCollisionMap CollisionMap { get; }

        bool IPixelCollisionLayer.IsSolidPixel(int x, int y) => IsSolid(x, y);
        bool IPixelCollisionLayer.IsOneWayPixel(int x, int y) => Has(x, y, OneWay);
        public bool IsWater(int x, int y) => Has(x, y, Water);
        public bool IsUpdraft(int x, int y) => Has(x, y, Updraft);
        public bool IsHazard(int x, int y) => Has(x, y, Hazard);
        public bool IsUnsafeGround(int x, int y) => Has(x, y, Unsafe);

        public static HikeTerrain CreateIsland() => new HikeTerrain(HikeWorldMap.Rows);

        public HikeTile TileAt(int tx, int ty) =>
            tx < 0 || tx >= TilesWide || ty >= TilesHigh ? HikeTile.Rock : ty < 0 ? HikeTile.Air : Tiles[ty * TilesWide + tx];

        public HikeTile TileAtPixel(int x, int y) => TileAt(FloorDiv(x, TileSize), FloorDiv(y, TileSize));

        public bool IsSolid(int x, int y)
        {
            if (x < 0 || x >= Width || y >= Height) return true;
            if (y < 0) return false;
            return (Pixels[y * Width + x] & Solid) != 0;
        }

        public bool Has(int x, int y, byte flag)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return false;
            return (Pixels[y * Width + x] & flag) != 0;
        }

        /// <summary>An air tile with solid rock somewhere above it in its column (caves, tunnels): drawn with a back wall.</summary>
        /// <summary>Open tiles more than this many steps (through open tiles) from open sky count as cave.</summary>
        public const int CaveDepth = 2;
        private byte[] _skyDistance;

        /// <summary>
        /// Inside a cave: an open tile that is more than <see cref="CaveDepth"/> steps from a tile with open sky straight
        /// above it. Overhangs and cave mouths stay outdoors; long tunnels and flooded passages are caves.
        /// </summary>
        public bool IsCovered(int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= TilesWide || ty >= TilesHigh) return false;
            _skyDistance ??= SkyDistances();
            return _skyDistance[ty * TilesWide + tx] > CaveDepth;
        }

        /// <summary>0 outdoors, rising to 1 a few tiles into a cave (for soft back-wall edges).</summary>
        public float CaveShade(int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= TilesWide || ty >= TilesHigh) return 0f;
            _skyDistance ??= SkyDistances();
            if (HikeLegend.IsSolidTile(TileAt(tx, ty))) return 0f;
            int d = _skyDistance[ty * TilesWide + tx];
            return d <= CaveDepth ? 0f : Math.Min(1f, (d - CaveDepth) / 3f);
        }

        private byte[] SkyDistances()
        {
            var dist = new byte[TilesWide * TilesHigh];
            var queue = new System.Collections.Generic.Queue<int>();
            for (int i = 0; i < dist.Length; i++) dist[i] = byte.MaxValue;
            for (int tx = 0; tx < TilesWide; tx++)
                for (int ty = 0; ty < TilesHigh; ty++)
                {
                    if (HikeLegend.IsSolidTile(TileAt(tx, ty))) break; // the first rock from the top ends the open sky column
                    dist[ty * TilesWide + tx] = 0;
                    queue.Enqueue(ty * TilesWide + tx);
                }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % TilesWide, y = i / TilesWide;
                byte next = (byte)Math.Min(254, dist[i] + 1);
                void Visit(int nx, int ny)
                {
                    if (nx < 0 || ny < 0 || nx >= TilesWide || ny >= TilesHigh) return;
                    int j = ny * TilesWide + nx;
                    if (dist[j] <= next || HikeLegend.IsSolidTile(TileAt(nx, ny))) return;
                    dist[j] = next;
                    queue.Enqueue(j);
                }
                Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
            }
            return dist;
        }

        /// <summary>Turns a cracked tile into air. Returns false if the tile was not cracked.</summary>
        public bool Break(int tx, int ty)
        {
            var tile = TileAt(tx, ty);
            if (tile != HikeTile.CrackFloor && tile != HikeTile.CrackWall && tile != HikeTile.Gate) return false;
            Tiles[ty * TilesWide + tx] = HikeTile.Air;
            RasterizeArea(tx - 1, ty - 1, tx + 1, ty + 1);
            _skyDistance = null;
            return true;
        }

        /// <summary>Cracked tiles of the same kind connected to (tx, ty) (a wall or floor breaks as one piece).</summary>
        public List<Point> CrackGroup(int tx, int ty)
        {
            var result = new List<Point>();
            var kind = TileAt(tx, ty);
            if (kind != HikeTile.CrackFloor && kind != HikeTile.CrackWall && kind != HikeTile.Gate) return result;
            var open = new Stack<Point>();
            var seen = new HashSet<Point>();
            open.Push(new Point(tx, ty));
            while (open.Count > 0)
            {
                var p = open.Pop();
                if (!seen.Add(p) || TileAt(p.X, p.Y) != kind) continue;
                result.Add(p);
                open.Push(new Point(p.X + 1, p.Y)); open.Push(new Point(p.X - 1, p.Y));
                open.Push(new Point(p.X, p.Y + 1)); open.Push(new Point(p.X, p.Y - 1));
            }
            return result;
        }

        private void RasterizeArea(int tx0, int ty0, int tx1, int ty1)
        {
            tx0 = Math.Max(0, tx0); ty0 = Math.Max(0, ty0);
            tx1 = Math.Min(TilesWide - 1, tx1); ty1 = Math.Min(TilesHigh - 1, ty1);
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    var tile = Tiles[ty * TilesWide + tx];
                    var shape = HikeLegend.ShapeOf(tile);
                    byte flags = tile switch
                    {
                        HikeTile.Water => Water,
                        HikeTile.Updraft => Updraft,
                        HikeTile.Bramble => Hazard,
                        _ => 0,
                    };
                    for (int ly = 0; ly < TileSize; ly++)
                    {
                        int row = (ty * TileSize + ly) * Width + tx * TileSize;
                        for (int lx = 0; lx < TileSize; lx++)
                        {
                            byte b = flags;
                            if (shape != PixelTileShape.Empty && PixelTileShapes.IsSolid(shape, lx, ly, TileSize))
                            {
                                b = tile == HikeTile.OneWay ? OneWay : Solid;
                                if (tile == HikeTile.CrackFloor || tile == HikeTile.CrackWall) b |= Unsafe;
                            }
                            // Brambles only fill the lower part of their tile (a bush, not a box).
                            if (tile == HikeTile.Bramble && ly < TileSize / 3) b = 0;
                            Pixels[row + lx] = b;
                        }
                    }
                }
            // Round the convex corners of rock (re-done over the area plus a margin so neighbours stay right).
            PixelTileShapes.RoundCorners(TilesWide, TilesHigh, TileSize, CornerRadius,
                (tx, ty) => tx >= tx0 && tx <= tx1 && ty >= ty0 && ty <= ty1 && TileAt(tx, ty) == HikeTile.Rock,
                (tx, ty) => ty < 0 || (tx >= 0 && tx < TilesWide && ty < TilesHigh && !HikeLegend.IsSolidTile(TileAt(tx, ty)) && TileAt(tx, ty) != HikeTile.OneWay),
                (x, y) => Pixels[y * Width + x] = 0);
            for (int cy = ty0 * TileSize / ChunkSize; cy <= ((ty1 + 1) * TileSize - 1) / ChunkSize; cy++)
                for (int cx = tx0 * TileSize / ChunkSize; cx <= ((tx1 + 1) * TileSize - 1) / ChunkSize; cx++)
                    DirtyChunks.Add(new Point(cx, cy));
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

        /// <summary>Pixel query view for <see cref="PixelTerrain.Systems.PixelMover"/> (one-way surfaces count as floors).</summary>
        public SideScrollerGrid Grid => CollisionMap.Grid();
    }
}
