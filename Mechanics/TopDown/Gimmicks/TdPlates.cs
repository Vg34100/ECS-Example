using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Gimmicks
{
    /// <summary>
    /// Pressure plates and gates (gimmick test areas). A plate is down while a prop sits on it or a body stands on it; a
    /// heavy plate only under a boulder or the hero in STONE. A room's gates are open while every plate in that room is
    /// down (they never close on someone standing in them).
    /// </summary>
    public static class TdPlates
    {

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TdSession, HashSet<Point>> Down = new System.Runtime.CompilerServices.ConditionalWeakTable<TdSession, HashSet<Point>>();

        public static bool IsPressed(TdSession session, Point tile) => Down.TryGetValue(session, out var set) && set.Contains(tile);

        public static char PlateAt(TdSession session, Point tile)
        {
            char c = session.Tile(tile);
            if (TdTiles.IsProp(c)) c = TdProps.Under(session, tile);
            return c == TdTiles.Plate || c == TdTiles.HeavyPlate ? c : '\0';
        }

        public static void Update(World world, TdSession session)
        {
            var set = Down.GetValue(session, _ => new HashSet<Point>());
            set.Clear();
            var rooms = new Dictionary<Point, (int plates, int down)>();
            bool stone = TdGimmickSystem.IsStone(world);
            var player = TdQuery.Player(world);
            for (int y = 0; y < session.Height; y++)
                for (int x = 0; x < session.Width; x++)
                {
                    var tile = new Point(x, y);
                    char plate = PlateAt(session, tile);
                    if (plate == '\0') continue;
                    var room = TdAreaDef.RoomOfTile(tile);
                    rooms.TryGetValue(room, out var count);
                    count.plates++;
                    if (IsHeld(world, session, tile, plate, stone, player)) { count.down++; set.Add(tile); }
                    rooms[room] = count;
                }
            if (rooms.Count == 0) return;
            bool changed = false;
            for (int y = 0; y < session.Height; y++)
                for (int x = 0; x < session.Width; x++)
                {
                    char c = session.Tile(x, y);
                    if (c != TdTiles.Gate && c != TdTiles.GateOpen) continue;
                    var tile = new Point(x, y);
                    if (!rooms.TryGetValue(TdAreaDef.RoomOfTile(tile), out var count)) continue;
                    bool open = count.down >= count.plates;
                    if (open && c == TdTiles.Gate) { session.SetTile(tile, TdTiles.GateOpen); changed = true; }
                    else if (!open && c == TdTiles.GateOpen && !TdProps.OccupiedByBody(world, tile)) { session.SetTile(tile, TdTiles.Gate); changed = true; }
                }
            if (changed)
            {
                TdSounds.Play(TdSounds.Shutter, 0.7f);
                TdRoomSystem.RefreshNavigation(world, session);
            }
        }

        private static bool IsHeld(World world, TdSession session, Point tile, char plate, bool stone, Entity player)
        {
            char on = session.Tile(tile);
            if (TdTiles.IsProp(on)) return plate == TdTiles.Plate || on == TdTiles.Boulder;
            var rect = new Rectangle(tile.X * TdTiles.Size + 3, tile.Y * TdTiles.Size + 3, TdTiles.Size - 6, TdTiles.Size - 6);
            if (player != null && TdQuery.Bounds(world, player).Intersects(rect)) return plate == TdTiles.Plate || stone;
            if (plate == TdTiles.HeavyPlate) return false;
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>())
                if (TdQuery.Bounds(world, e).Intersects(rect)) return true;
            return false;
        }
    }
}
