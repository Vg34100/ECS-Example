using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    public enum TdTheme { Vale, Cellar, Mire, Interior }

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
        public TdRoomDef AfterBoss(int tileX, int tileY, string area, int roomX, int roomY, int toX, int toY)
        {
            BossExitTile = new Point(tileX, tileY);
            BossExit = new TdWarp(area, new Point(roomX * TdTiles.RoomW + toX, roomY * TdTiles.RoomH + toY));
            return this;
        }
    }

    /// <summary>An area: the overworld, a dungeon or an interior, a grid of rooms.</summary>
    public sealed class TdAreaDef
    {
        public string Id;
        public string Name;
        public TdTheme Theme;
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
            var list = new List<TdAreaDef> { BuildOverworld(), BuildCellar(), BuildMire(), BuildShop(), BuildCliffCave(), BuildHermitCave(), BuildRuinsCave() };
            var map = new Dictionary<string, TdAreaDef>();
            foreach (var a in list) map[a.Id] = a;
            return map;
        }

        /// <summary>Global tile of the '@' in the start area.</summary>
        public static Point StartTile()
        {
            var area = Get(StartArea);
            var grid = area.BuildRawGrid();
            for (int y = 0; y < area.TilesH; y++)
                for (int x = 0; x < area.TilesW; x++)
                    if (grid[x, y] == TdTiles.PlayerStart) return new Point(x, y);
            return new Point(area.TilesW / 2, area.TilesH / 2);
        }
    }
}
