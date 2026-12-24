using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    public enum TdTheme { Vale, Cellar, Mire, Interior, Mill, Lamp, Beast }

    /// <summary>A stairs / door target: area id and the global tile the player appears on.</summary>
    public sealed class TdWarp
    {
        public string Area;
        public Point Tile;
        public TdWarp(string area, Point tile) { Area = area; Tile = tile; }
    }

    /// <summary>
    /// One 20x10 room as text (legend in <see cref="TdTiles"/>) plus the data of its special tiles, listed in reading
    /// order (left to right, top to bottom): warps for '>' (and 'O', the bush over stairs), chests 'C', npcs 'N',
    /// signs 's', shop wares '$'.
    /// </summary>
    public sealed class TdRoomDef
    {
        public Point Cell;
        public string[] Rows;
        public string Name;
        public List<TdWarp> Warps = new List<TdWarp>();
        public List<string> Chests = new List<string>();
        public List<string> Npcs = new List<string>();
        public List<string> Signs = new List<string>();
        public List<string> Wares = new List<string>();
        /// <summary>What appears when the last enemy falls ("key"), once.</summary>
        public string ClearReward;
        /// <summary>Boss rooms: after the boss falls, this local tile becomes stairs to <see cref="BossExit"/>.</summary>
        public Point? BossExitTile;
        public TdWarp BossExit;

        /// <summary>Warp to a global tile of the target area (the open overworld uses global tiles).</summary>
        public TdRoomDef WarpTo(string area, Point globalTile)
        {
            Warps.Add(new TdWarp(area, globalTile));
            return this;
        }

        public TdRoomDef Warp(string area, int roomX, int roomY, int tileX, int tileY)
        {
            Warps.Add(new TdWarp(area, new Point(roomX * TdTiles.RoomW + tileX, roomY * TdTiles.RoomH + tileY)));
            return this;
        }
        public TdRoomDef Chest(params string[] contents) { Chests.AddRange(contents); return this; }
        public TdRoomDef Npc(params string[] ids) { Npcs.AddRange(ids); return this; }
        public TdRoomDef Sign(params string[] texts) { Signs.AddRange(texts); return this; }
        public TdRoomDef Ware(params string[] wares) { Wares.AddRange(wares); return this; }
        public TdRoomDef Clear(string reward) { ClearReward = reward; return this; }
        public TdRoomDef Named(string name) { Name = name; return this; }
        /// <summary>Wind zones (local tiles, force in px/s): push light bodies (HEFT prototype).</summary>
        public List<(Rectangle tiles, Vector2 force)> Winds = new List<(Rectangle, Vector2)>();
        /// <summary>TWO VALES prototype (round 3): the room in the other vale (null = the same in both), and its wind zones there.</summary>
        public string[] AltRows;
        public List<(Rectangle tiles, Vector2 force)> AltWinds = new List<(Rectangle, Vector2)>();
        public TdRoomDef Other(params string[] rows) { AltRows = rows; return this; }
        public TdRoomDef OtherWind(int x, int y, int w, int h, float fx, float fy) { AltWinds.Add((new Rectangle(x, y, w, h), new Vector2(fx, fy))); return this; }
        public TdRoomDef Wind(int x, int y, int w, int h, float fx, float fy) { Winds.Add((new Rectangle(x, y, w, h), new Vector2(fx, fy))); return this; }
        public TdRoomDef AfterBossTo(int tileX, int tileY, string area, Point globalTile)
        {
            BossExitTile = new Point(tileX, tileY);
            BossExit = new TdWarp(area, globalTile);
            return this;
        }

        public TdRoomDef AfterBoss(int tileX, int tileY, string area, int roomX, int roomY, int toX, int toY)
        {
            BossExitTile = new Point(tileX, tileY);
            BossExit = new TdWarp(area, new Point(roomX * TdTiles.RoomW + toX, roomY * TdTiles.RoomH + toY));
            return this;
        }
    }

    /// <summary>A named part of the open overworld: camera clamp, name banner, ground tint (rectangle in tiles).</summary>
    public sealed class TdRegion
    {
        public string Name;
        public Rectangle Tiles;
        public Color Tint;
        public TdRegion(string name, Rectangle tiles, Color tint) { Name = name; Tiles = tiles; Tint = tint; }
        public Rectangle WorldRect => new Rectangle(Tiles.X * TdTiles.Size, Tiles.Y * TdTiles.Size, Tiles.Width * TdTiles.Size, Tiles.Height * TdTiles.Size);
    }

    /// <summary>An open map as written (one block of rows) with its special tiles keyed by global tile.</summary>
    public sealed class TdOpenMap
    {
        public string[] Rows;
        public readonly Dictionary<Point, string> Chests = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Npcs = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Signs = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Wares = new Dictionary<Point, string>();
        public readonly Dictionary<Point, TdWarp> Warps = new Dictionary<Point, TdWarp>();
        public readonly List<TdRegion> Regions = new List<TdRegion>();
        /// <summary>Wind zones in global tiles (round 3: the HEFT CHARM's updraft spots).</summary>
        public readonly List<(Rectangle tiles, Vector2 force)> Winds = new List<(Rectangle, Vector2)>();
    }

    /// <summary>An area: the overworld, a dungeon or an interior, a grid of rooms.</summary>
    public sealed class TdAreaDef
    {
        /// <summary>Open map: a follow camera, no screen edges, things spawn near the view (rooms are only 20x10 chunks).</summary>
        public bool Open;
        public readonly List<TdRegion> Regions = new List<TdRegion>();
        /// <summary>Open maps: wind zones in global tiles (rooms keep their own local ones).</summary>
        public readonly List<(Rectangle tiles, Vector2 force)> OpenWinds = new List<(Rectangle, Vector2)>();

        public TdRegion RegionAt(Point tile)
        {
            foreach (var r in Regions) if (r.Tiles.Contains(tile)) return r;
            return null;
        }

        /// <summary>
        /// Builds an open area from one block of rows: sliced into 20x10 chunks (rooms), each chunk's special-tile data
        /// listed in reading order so the room-based loading, flags and saves work unchanged.
        /// </summary>
        public static TdAreaDef FromOpenMap(string id, string name, TdTheme theme, string music, TdOpenMap map)
        {
            int h = map.Rows.Length, w = map.Rows[0].Length;
            if (w % TdTiles.RoomW != 0 || h % TdTiles.RoomH != 0) throw new ArgumentException($"open map {id} must be a multiple of {TdTiles.RoomW}x{TdTiles.RoomH}");
            var area = new TdAreaDef { Id = id, Name = name, Theme = theme, Music = music, Open = true, RoomsW = w / TdTiles.RoomW, RoomsH = h / TdTiles.RoomH };
            area.Regions.AddRange(map.Regions);
            area.OpenWinds.AddRange(map.Winds);
            for (int cy = 0; cy < area.RoomsH; cy++)
                for (int cx = 0; cx < area.RoomsW; cx++)
                {
                    var rows = new string[TdTiles.RoomH];
                    for (int ly = 0; ly < TdTiles.RoomH; ly++) rows[ly] = map.Rows[cy * TdTiles.RoomH + ly].Substring(cx * TdTiles.RoomW, TdTiles.RoomW);
                    var room = area.Room(cx, cy, rows);
                    for (int ly = 0; ly < TdTiles.RoomH; ly++)
                        for (int lx = 0; lx < TdTiles.RoomW; lx++)
                        {
                            var p = new Point(cx * TdTiles.RoomW + lx, cy * TdTiles.RoomH + ly);
                            if (map.Chests.TryGetValue(p, out var chest)) room.Chests.Add(chest);
                            if (map.Npcs.TryGetValue(p, out var npc)) room.Npcs.Add(npc);
                            if (map.Signs.TryGetValue(p, out var sign)) room.Signs.Add(sign);
                            if (map.Wares.TryGetValue(p, out var ware)) room.Wares.Add(ware);
                            if (map.Warps.TryGetValue(p, out var warp)) room.Warps.Add(warp);
                        }
                    var center = new Point(cx * TdTiles.RoomW + TdTiles.RoomW / 2, cy * TdTiles.RoomH + TdTiles.RoomH / 2);
                    room.Name = area.RegionAt(center)?.Name;
                }
            return area;
        }

        /// <summary>
        /// Round 4: gives each 20x10 chunk of an open map its rows in the other phase (TWO VALES layers, see
        /// <see cref="Powers.TdPowerRules.OnAreaLoaded"/>), sliced from one block of rows the same size as the map.
        /// </summary>
        public static void SetOtherLayer(TdAreaDef area, string[] rows)
        {
            if (rows.Length != area.TilesH || rows[0].Length != area.TilesW) throw new ArgumentException($"other layer of {area.Id} must be {area.TilesW}x{area.TilesH}");
            foreach (var room in area.Rooms.Values)
            {
                var alt = new string[TdTiles.RoomH];
                for (int ly = 0; ly < TdTiles.RoomH; ly++) alt[ly] = rows[room.Cell.Y * TdTiles.RoomH + ly].Substring(room.Cell.X * TdTiles.RoomW, TdTiles.RoomW);
                room.AltRows = alt;
            }
        }

        public string Id;
        public string Name;
        public TdTheme Theme;
        /// <summary>A gimmick test area (round 2): not part of the game, only reached by the gimmick:name scenario key.</summary>
        public bool Prototype;
        public int RoomsW, RoomsH;
        /// <summary>Key ring id for dungeons (small / great keys), null outside.</summary>
        public string Dungeon;
        public string Music;
        /// <summary>Boss kind letter used by 'Z' in this area.</summary>
        public string BossKind;
        public readonly Dictionary<Point, TdRoomDef> Rooms = new Dictionary<Point, TdRoomDef>();

        public int TilesW => RoomsW * TdTiles.RoomW;
        public int TilesH => RoomsH * TdTiles.RoomH;

        public TdRoomDef Room(int x, int y, params string[] rows)
        {
            var room = new TdRoomDef { Cell = new Point(x, y), Rows = rows };
            Rooms[room.Cell] = room;
            return room;
        }

        public bool HasRoom(Point cell) => Rooms.ContainsKey(cell);

        /// <summary>The assembled tile grid [x, y] (missing rooms are wall), entity letters kept.</summary>
        public char[,] BuildRawGrid()
        {
            var grid = new char[TilesW, TilesH];
            for (int y = 0; y < TilesH; y++)
                for (int x = 0; x < TilesW; x++)
                    grid[x, y] = TdTiles.Wall;
            foreach (var room in Rooms.Values)
            {
                for (int ly = 0; ly < TdTiles.RoomH; ly++)
                {
                    string row = ly < room.Rows.Length ? room.Rows[ly] : string.Empty;
                    for (int lx = 0; lx < TdTiles.RoomW; lx++)
                        grid[room.Cell.X * TdTiles.RoomW + lx, room.Cell.Y * TdTiles.RoomH + ly] = lx < row.Length ? row[lx] : TdTiles.Wall;
                }
            }
            return grid;
        }

        public static Point RoomOfTile(Point tile) => new Point(FloorDiv(tile.X, TdTiles.RoomW), FloorDiv(tile.Y, TdTiles.RoomH));
        private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
    }

    /// <summary>All of THORNVALE's areas (maps in TdWorld.*.cs).</summary>
    public static partial class TdWorld
    {
        public const string StartArea = "ow";
        public const string Overworld = "ow", Cellar = "d1", Mire = "d2";

        private static Dictionary<string, TdAreaDef> _areas;
        public static IReadOnlyDictionary<string, TdAreaDef> Areas => _areas ??= Build();

        public static TdAreaDef Get(string id) => id != null && Areas.TryGetValue(id, out var area) ? area : Areas[StartArea];

        private static Dictionary<string, TdAreaDef> Build()
        {
            var list = new List<TdAreaDef> { BuildOverworld(), BuildCellar(), BuildMire(), BuildMillrace(), BuildShop(), BuildCliffCave(), BuildHermitCave(), BuildRuinsCave(), BuildWoodCave(), BuildMarshCellar(),
                BuildSwapLab(), BuildHeftLab(), BuildBindLab(), BuildValesLab(), BuildShrinkLab(), BuildImprintLab(),
                BuildLampVale(), BuildLampHouse(), BuildChangeVale(), BuildTownBack(), BuildTownScout() };
            var map = new Dictionary<string, TdAreaDef>();
            foreach (var a in list) map[a.Id] = a;
            return map;
        }

        /// <summary>Global tile of the '@' in the start area.</summary>
        public static Point StartTile() => StartTileOf(Get(StartArea));

        /// <summary>Global tile of the '@' in an area (its middle if it has none).</summary>
        public static Point StartTileOf(TdAreaDef area)
        {
            var grid = area.BuildRawGrid();
            for (int y = 0; y < area.TilesH; y++)
                for (int x = 0; x < area.TilesW; x++)
                    if (grid[x, y] == TdTiles.PlayerStart) return new Point(x, y);
            return new Point(area.TilesW / 2, area.TilesH / 2);
        }
    }
}
