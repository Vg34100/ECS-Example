using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// The open overworld's bookkeeping (called by <see cref="TdRoomSystem"/>): the chunk and region the hero is in
    /// (visit map, region banner, autosave), the map fog, the last safe spot (pit falls return there), spawn points
    /// that come alive near the view (shared ProximitySpawner) and go away far from it, and the NavigationField window.
    /// </summary>
    public static class TdOpenWorld
    {
        /// <summary>Arriving in the open area: everything near spawns at once, the rest waits for the view.</summary>
        public static void Enter(World world, TdSession session, Point room)
        {
            TdRoomSystem.DespawnRoom(world);
            session.Room = room;
            session.ShuttersClosed = session.ShuttersPending = session.RoomHadEnemies = false;
            var player = TdQuery.Player(world);
            Vector2 center = player != null ? TdQuery.Center(world, player) : TdSession.RoomRect(room).Center.ToVector2();
            if (player != null) session.RoomEntrySpot = world.GetComponent<PositionComponent>(player).Value;
            session.Region = session.Area.RegionAt(TdSession.TileAt(center));
            session.Save.Visited.Add(session.RoomVisitKey(room));
            session.Spawner.Reset();
            UpdateSpawns(world, session, initial: true);
            session.NavWindow = Rectangle.Empty;
            UpdateNavWindow(world, session, center);
            Reveal(world, session);
            SaveSpot(session, center);
        }

        public static void Tick(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            var chunk = TdSession.RoomOfWorld(center);
            if (chunk != session.Room && session.Area.HasRoom(chunk))
            {
                session.Room = chunk;
                session.Save.Visited.Add(session.RoomVisitKey(chunk));
                if (TdLog.Enabled) System.Console.WriteLine($"[thornvale] chunk {chunk.X},{chunk.Y} ({session.Area.RegionAt(TdSession.TileAt(center))?.Name})");
                SaveSpot(session, center);
            }
            var region = session.Area.RegionAt(TdSession.TileAt(center));
            if (region != null && region != session.Region)
            {
                session.Region = region;
                session.AreaTitle = region.Name;
                session.AreaTitleTime = TdTuning.RegionTitleSeconds;
            }
            if (pc.Action == TdPlayerAction.Free && OnSafeGround(session, world, player))
                session.RoomEntrySpot = world.GetComponent<PositionComponent>(player).Value;
            Reveal(world, session);
            UpdateSpawns(world, session, initial: false);
            UpdateNavWindow(world, session, center);
        }

        private static void SaveSpot(TdSession session, Vector2 center)
        {
            var tile = TdSession.TileAt(center);
            session.Save.Area = session.Area.Id;
            session.Save.TileX = tile.X;
            session.Save.TileY = tile.Y;
            session.StoreSeen();
            TdSaveStore.Save(session.Save);
        }

        private static void Reveal(World world, TdSession session)
        {
            var view = TdCamera.View(world);
            session.Seen?.Reveal(view.X, view.Y, view.Width, view.Height);
        }

        /// <summary>Every tile under the hero's box is plain walkable ground (no pit, no water edge).</summary>
        public static bool OnSafeGround(TdSession session, World world, Entity player)
        {
            var box = TdQuery.Bounds(world, player);
            box.Inflate(2, 2);
            for (int y = box.Top / TdTiles.Size; y <= (box.Bottom - 1) / TdTiles.Size; y++)
                for (int x = box.Left / TdTiles.Size; x <= (box.Right - 1) / TdTiles.Size; x++)
                {
                    char c = session.Tile(x, y);
                    if (c == TdTiles.Pit || TdTiles.BlocksPlayer(c) && c != TdTiles.Tree && c != TdTiles.Wall) return false;
                }
            return true;
        }

        /// <summary>Spawns what came near the view and removes room things that went far away.</summary>
        public static void UpdateSpawns(World world, TdSession session, bool initial)
        {
            var view = TdCamera.View(world);
            var near = view; near.Inflate(TdTuning.SpawnMargin, TdTuning.SpawnMargin);
            var far = view; far.Inflate(TdTuning.DespawnMargin, TdTuning.DespawnMargin);
            session.ActiveRect = far;

            // Far away: removed (spawn points may come back), and things whose entity vanished were beaten / picked up.
            foreach (var e in world.Query<TdRoomEntityComponent, PositionComponent>().ToList())
            {
                var p = world.GetComponent<PositionComponent>(e).Value;
                if (far.Contains(p.ToPoint())) continue;
                if (session.Spawner.TryPointOf(e.Id, out int point)) session.Spawner.MarkGone(point);
                world.RemoveEntity(e);
            }
            foreach (var (index, handle) in session.Spawner.Live().ToList())
                if (EntityLookup.Find(world, handle) == null) session.Spawner.MarkDefeated(index);

            foreach (int index in session.Spawner.Update(view, near, far, initial))
            {
                var spawn = session.OpenSpawns[session.Spawner.Points[index].Tag];
                var center = TdSession.TileCenter(spawn.Tile);
                Entity made = null;
                if (spawn.Letter == TdTiles.SmallKey || spawn.Letter == TdTiles.HeartPiece)
                {
                    string flag = session.FlagKey("pick", spawn.Tile);
                    if (!session.Has(flag))
                        made = TdPickupSystem.Spawn(world, session, center, spawn.Letter == TdTiles.SmallKey ? TdPickupKind.SmallKey : TdPickupKind.HeartPiece, 0f, flag);
                }
                else if (TdTiles.IsEnemyLetter(spawn.Letter) && spawn.Letter != TdTiles.Boss
                    && TdEnemyRecipes.TryForLetter(spawn.Letter, session.Area.BossKind, out var recipe))
                {
                    made = TdEnemyRecipes.Spawn(world, recipe, center, spawn.Tile, TdAreaDef.RoomOfTile(spawn.Tile), index);
                }
                if (made != null) session.Spawner.Bind(index, made.Id);
                else session.Spawner.MarkDefeated(index);
            }
        }

        /// <summary>The NavigationField covers a window around the hero, snapped to a coarse grid (rebuilt when it moves).</summary>
        public static void UpdateNavWindow(World world, TdSession session, Vector2 center)
        {
            var tile = TdSession.TileAt(center);
            int snap = TdTuning.NavWindowSnap;
            int x = (int)System.Math.Floor(tile.X / (double)snap) * snap - TdTuning.NavWindowW / 2;
            int y = (int)System.Math.Floor(tile.Y / (double)snap) * snap - TdTuning.NavWindowH / 2;
            x = System.Math.Clamp(x, 0, System.Math.Max(0, session.Width - TdTuning.NavWindowW));
            y = System.Math.Clamp(y, 0, System.Math.Max(0, session.Height - TdTuning.NavWindowH));
            var window = new Rectangle(x, y, TdTuning.NavWindowW, TdTuning.NavWindowH);
            if (window == session.NavWindow) return;
            session.NavWindow = window;
            TdRoomSystem.RefreshNavigation(world, session);
        }
    }
}
