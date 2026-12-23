using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Rooms and areas: walking off a screen edge scrolls to the next room (shared RoomCamera), stairs fade to another
    /// area, entering a room spawns its enemies and pickups (the old room's are removed), shutters close while
    /// enemies live, cleared rooms pay their reward, pits drop the player back to the room's entry spot.
    /// Also keeps the shared NavigationField in step with the current room's walls.
    /// </summary>
    public class TdRoomSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null || session.Grid == null || session.Screen != TdScreen.Play) return;

            switch (session.Transition)
            {
                case TdTransition.Scroll: UpdateScroll(world, session, player); return;
                case TdTransition.FadeOut:
                    session.TransitionTime += deltaTime;
                    if (session.TransitionTime >= TdTuning.FadeSeconds)
                    {
                        var warp = session.PendingWarp;
                        session.PendingWarp = null;
                        if (warp != null) EnterArea(world, session, warp.Area, warp.Tile);
                        session.Transition = TdTransition.FadeIn;
                        session.TransitionTime = TdTuning.FadeSeconds;
                    }
                    return;
                case TdTransition.FadeIn:
                    session.TransitionTime -= deltaTime;
                    if (session.TransitionTime <= 0f) { session.Transition = TdTransition.None; session.TransitionTime = 0f; }
                    return;
            }
            if (TdQuery.Frozen(world, session)) return;

            var pc = world.GetComponent<TdPlayerComponent>(player);
            Vector2 center = TdQuery.Center(world, player);

            if (pc.Action == TdPlayerAction.Falling)
            {
                if (pc.ActionTime >= TdTuning.PitFallSeconds) Respawn(world, session, player);
                return;
            }
            if (pc.Action == TdPlayerAction.Dead) return;

            if (session.IsOpen) TdOpenWorld.Tick(world, session, player, pc, center);

            // Room edges
            var rect = session.IsOpen ? session.AreaRect : TdSession.RoomRect(session.Room);
            if (!rect.Contains(center) && (pc.Action == TdPlayerAction.Free || pc.Action == TdPlayerAction.Dash || pc.Action == TdPlayerAction.HookPull))
            {
                var dir = new Point(center.X < rect.Left ? -1 : center.X >= rect.Right ? 1 : 0, center.Y < rect.Top ? -1 : center.Y >= rect.Bottom ? 1 : 0);
                var next = new Point(session.Room.X + dir.X, session.Room.Y + dir.Y);
                if (!session.IsOpen && session.Area.HasRoom(next)) { BeginScroll(world, session, player, next, dir); return; }
                var pos = world.GetComponent<PositionComponent>(player);
                pos.Value = new Vector2(Math.Clamp(pos.Value.X, rect.Left, rect.Right - TdTuning.PlayerBox), Math.Clamp(pos.Value.Y, rect.Top, rect.Bottom - TdTuning.PlayerBox));
                world.AddComponent(player, pos);
            }

            // Stairs
            var tile = TdSession.TileAt(center);
            char c = session.Tile(tile);
            if (c == TdTiles.Stairs && session.Warps.TryGetValue(tile, out var target))
            {
                if (!session.ArrivedOnStairs && pc.Action == TdPlayerAction.Free) { BeginWarp(session, target); TdSounds.Play(TdSounds.Stairs); return; }
            }
            else session.ArrivedOnStairs = false;

            // Pits
            if (c == TdTiles.Pit && pc.Action != TdPlayerAction.Dash && pc.Action != TdPlayerAction.HookPull && pc.Action != TdPlayerAction.Hop
                && !Gimmicks.TdGimmickSystem.HeldUpByWind(world, session))
            {
                pc.Action = TdPlayerAction.Falling;
                pc.ActionTime = 0f;
                world.AddComponent(player, pc);
                var v = world.GetComponent<VelocityComponent>(player); v.Value = Vector2.Zero; world.AddComponent(player, v);
                TdSounds.Play(TdSounds.Fall);
                return;
            }

            if (session.IsOpen) return;
            CloseShuttersWhenInside(world, session, player);
            UpdateRoomState(world, session);
        }

        // ------------------------------------------------------------------ transitions

        private static void BeginScroll(World world, TdSession session, Entity player, Point next, Point dir)
        {
            session.Transition = TdTransition.Scroll;
            session.ScrollTarget = next;
            var pos = world.GetComponent<PositionComponent>(player).Value;
            var rect = TdSession.RoomRect(next);
            const float inset = 14f;
            Vector2 to = pos;
            if (dir.X > 0) to.X = rect.Left + inset - TdTuning.PlayerBox / 2f;
            if (dir.X < 0) to.X = rect.Right - inset - TdTuning.PlayerBox / 2f;
            if (dir.Y > 0) to.Y = rect.Top + inset - TdTuning.PlayerBox / 2f;
            if (dir.Y < 0) to.Y = rect.Bottom - inset - TdTuning.PlayerBox / 2f;
            session.ScrollPlayerTo = to;
            session.ScrollPlayerFrom = pos;
            DespawnRoom(world);
            RoomCameraSystem.BeginScroll(world, next);
            var pc = world.GetComponent<TdPlayerComponent>(player);
            if (pc.Action != TdPlayerAction.Free) { pc.Action = TdPlayerAction.Free; world.AddComponent(player, pc); }
        }

        private static void UpdateScroll(World world, TdSession session, Entity player)
        {
            RoomCameraSystem.TryGet(world, out var cam);
            float t = cam.ScrollProgress;
            var pos = world.GetComponent<PositionComponent>(player);
            pos.Value = Vector2.Lerp(session.ScrollPlayerFrom, session.ScrollPlayerTo, t);
            world.AddComponent(player, pos);
            if (cam.Scrolling) return;
            pos.Value = session.ScrollPlayerTo;
            world.AddComponent(player, pos);
            var body = world.GetComponent<TdBodyComponent>(player); body.Remainder = Vector2.Zero; world.AddComponent(player, body);
            session.Transition = TdTransition.None;
            EnterRoom(world, session, session.ScrollTarget);
        }

        public static void BeginWarp(TdSession session, TdWarp warp)
        {
            session.PendingWarp = warp;
            session.Transition = TdTransition.FadeOut;
            session.TransitionTime = 0f;
        }

        /// <summary>Loads an area and puts the player on <paramref name="tile"/> (global tile of that area).</summary>
        public static void EnterArea(World world, TdSession session, string areaId, Point tile)
        {
            string previous = session.Area?.Id;
            DespawnRoom(world);
            foreach (var e in world.Query<TdFxComponent>().ToList()) world.RemoveEntity(e);
            session.LoadArea(areaId);
            Gimmicks.TdProps.SpawnAll(world, session);
            session.EntryArea = session.Area.Id;
            session.EntryTile = tile;
            var player = TdQuery.Player(world);
            if (player != null)
            {
                var pos = world.GetComponent<PositionComponent>(player);
                pos.Value = TdSession.TileCenter(tile) - new Vector2(TdTuning.PlayerBox / 2f);
                world.AddComponent(player, pos);
                var body = world.GetComponent<TdBodyComponent>(player); body.Remainder = Vector2.Zero; world.AddComponent(player, body);
                var pc = world.GetComponent<TdPlayerComponent>(player);
                if (pc.Action != TdPlayerAction.Dead) { pc.Action = TdPlayerAction.Free; pc.ActionTime = 0f; }
                world.AddComponent(player, pc);
            }
            session.ArrivedOnStairs = session.Tile(tile) == TdTiles.Stairs;
            var room = TdAreaDef.RoomOfTile(tile);
            TdCamera.UseFor(world, session, room);
            if (previous != areaId)
            {
                session.AreaTitle = session.IsOpen ? session.Area.RegionAt(tile)?.Name ?? session.Area.Name : session.Area.Name;
                session.AreaTitleTime = 2.6f;
            }
            if (session.IsOpen) { TdOpenWorld.Enter(world, session, room); return; }
            EnterRoom(world, session, room);
        }

        public static void EnterRoom(World world, TdSession session, Point room)
        {
            DespawnRoom(world);
            TdBossSystem.EndGust(session); // a boss gust never outlives its room
            if (TdLog.Enabled) Console.WriteLine($"[thornvale] room {session.Area?.Id} {room.X},{room.Y}");
            session.Room = room;
            session.ActiveRect = TdSession.RoomRect(room);
            session.ShuttersClosed = false;
            session.ShuttersPending = false;
            session.RoomHadEnemies = false;
            session.LastKillSpot = TdSession.RoomRect(room).Center.ToVector2();
            var player = TdQuery.Player(world);
            if (player != null) session.RoomEntrySpot = world.GetComponent<PositionComponent>(player).Value;
            session.Save.Visited.Add(session.RoomVisitKey(room));
            SpawnRoom(world, session, room);
            RefreshNavigation(world, session);
            if (player != null)
            {
                var tile = TdSession.TileAt(TdQuery.Center(world, player));
                session.Save.Area = session.Area.Id;
                session.Save.TileX = tile.X;
                session.Save.TileY = tile.Y;
                TdSaveStore.Save(session.Save);
            }
        }

        private static void SpawnRoom(World world, TdSession session, Point room)
        {
            int live = 0, variant = 0;
            bool cleared = session.Cleared.Contains(room);
            if (session.Spawns.TryGetValue(room, out var spawns))
            {
                foreach (var spawn in spawns)
                {
                    var center = TdSession.TileCenter(spawn.Tile);
                    if (spawn.Letter == TdTiles.SmallKey || spawn.Letter == TdTiles.HeartPiece)
                    {
                        string flag = session.FlagKey("pick", spawn.Tile);
                        if (!session.Has(flag))
                            TdPickupSystem.Spawn(world, session, center, spawn.Letter == TdTiles.SmallKey ? TdPickupKind.SmallKey : TdPickupKind.HeartPiece, 0f, flag);
                        continue;
                    }
                    if (!TdTiles.IsEnemyLetter(spawn.Letter)) continue;
                    if (spawn.Letter == TdTiles.Boss)
                    {
                        if (session.Has(session.RoomKey("boss", room))) continue;
                        if (TdEnemyRecipes.TryForLetter(spawn.Letter, session.Area.BossKind, out var bossRecipe))
                        {
                            TdEnemyRecipes.Spawn(world, bossRecipe, center, spawn.Tile, room, 0);
                            live++;
                        }
                        continue;
                    }
                    if (cleared) continue;
                    if (TdEnemyRecipes.TryForLetter(spawn.Letter, session.Area.BossKind, out var recipe))
                    {
                        TdEnemyRecipes.Spawn(world, recipe, center, spawn.Tile, room, variant++);
                        live++;
                    }
                }
            }
            session.RoomHadEnemies = live > 0;
            var def = session.RoomDef;
            // A cleared room whose reward was never picked up offers it again.
            if (live == 0 && cleared && def?.ClearReward != null && !session.Has(session.RoomKey("clear", room)) && !RewardOut(world))
                SpawnClearReward(world, session, TdSession.RoomRect(room).Center.ToVector2());
            if (live > 0 && TdRules.RoomHasEdgeShutters(session, room) && !session.IsBossRoomDone(room))
                session.ShuttersPending = true;
        }

        /// <summary>The room's creatures are replaced by the ones its spawn list has now (TWO VALES: the other vale's creatures).</summary>
        public static void RespawnEnemies(World world, TdSession session)
        {
            foreach (var e in world.Query<TdEnemyComponent, TdRoomEntityComponent>().ToList())
                if (!world.GetComponent<TdEnemyComponent>(e).Boss) world.RemoveEntity(e);
            session.Cleared.Remove(session.Room);
            SpawnRoom(world, session, session.Room);
        }

        /// <summary>Closes pending edge shutters once the hero's box is clear of the room's edge tiles.</summary>
        private static void CloseShuttersWhenInside(World world, TdSession session, Entity player)
        {
            if (!session.ShuttersPending || !session.RoomHadEnemies) return;
            var room = TdSession.RoomRect(session.Room);
            room.Inflate(-TdTiles.Size, -TdTiles.Size);
            var box = TdQuery.Bounds(world, player);
            if (!room.Contains(box)) return;
            session.ShuttersPending = false;
            TdRules.SetEdgeShutters(session, session.Room, closed: true);
            session.ShuttersClosed = true;
            TdSounds.Play(TdSounds.Shutter, 0.7f);
            RefreshNavigation(world, session);
        }

        private static bool RewardOut(World world)
        {
            foreach (var e in world.Query<TdPickupComponent>())
                if (world.GetComponent<TdPickupComponent>(e).Kind == TdPickupKind.SmallKey) return true;
            return false;
        }

        private static void SpawnClearReward(World world, TdSession session, Vector2 near)
        {
            var spot = NearestFloor(session, near);
            TdPickupSystem.Spawn(world, session, spot, TdPickupKind.SmallKey, 0f, session.RoomKey("clear", session.Room));
            TdSounds.Play(TdSounds.Secret);
            TdActions.Burst(world, spot, TdFxKind.Sparkle, new Color(255, 230, 120), 10, 40f, 0.6f);
            session.ShowToast("A SMALL KEY APPEARED.");
        }

        public static Vector2 NearestFloor(TdSession session, Vector2 near)
        {
            var start = TdSession.TileAt(near);
            var room = session.IsOpen ? session.AreaRect : TdSession.RoomRect(session.Room);
            for (int r = 0; r < 8; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        var p = new Point(start.X + dx, start.Y + dy);
                        if (!room.Contains(TdSession.TileCenter(p))) continue;
                        if (!TdTiles.BlocksWalker(session.Tile(p))) return TdSession.TileCenter(p);
                    }
            return near;
        }

        private void UpdateRoomState(World world, TdSession session)
        {
            if (!session.RoomHadEnemies) return;
            int live = 0;
            foreach (var e in world.Query<TdEnemyComponent>())
            {
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                if (!enemy.Dying) live++;
            }
            if (live > 0) return;
            session.RoomHadEnemies = false;
            session.ShuttersPending = false;
            if (session.IsDungeon) session.Cleared.Add(session.Room);
            if (session.ShuttersClosed)
            {
                TdRules.SetEdgeShutters(session, session.Room, closed: false);
                session.ShuttersClosed = false;
                TdSounds.Play(TdSounds.Shutter);
                RefreshNavigation(world, session);
            }
            var def = session.RoomDef;
            if (def?.ClearReward != null && !session.Has(session.RoomKey("clear", session.Room)) && !RewardOut(world))
                SpawnClearReward(world, session, session.LastKillSpot);
        }

        public static void Respawn(World world, TdSession session, Entity player)
        {
            var pc = world.GetComponent<TdPlayerComponent>(player);
            bool fatal = TdRules.Hurt(session.Save, TdTuning.PitDamage);
            TdActions.SyncPlayerHealth(world, session);
            var pos = world.GetComponent<PositionComponent>(player);
            pos.Value = session.RoomEntrySpot;
            world.AddComponent(player, pos);
            if (fatal) { pc.Action = TdPlayerAction.Dead; pc.ActionTime = 0f; session.Save.Deaths++; }
            else
            {
                pc.Action = TdPlayerAction.Free;
                InvulnerabilitySystem.Grant(world, player, 0.8f);
                TdSounds.Play(TdSounds.Hurt);
            }
            world.AddComponent(player, pc);
        }

        /// <summary>Removes everything that belongs to a room (enemies, drops, shots, seeds).</summary>
        public static void DespawnRoom(World world)
        {
            foreach (var e in world.Query<TdRoomEntityComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ECS_Base.Mechanics.Combat.Components.ProjectileSpawnRequestComponent>().ToList()) world.RemoveEntity(e);
        }

        /// <summary>Rebuilds the shared NavigationField from the current room's walls (walker rules), merged in row runs.</summary>
        public static void RefreshNavigation(World world, TdSession session)
        {
            if (session.Grid == null) return;
            var walls = new List<Rectangle>();
            var window = session.IsOpen && session.NavWindow.Width > 0
                ? session.NavWindow
                : new Rectangle(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH, TdTiles.RoomW, TdTiles.RoomH);
            var origin = window.Location;
            for (int ly = 0; ly < window.Height; ly++)
            {
                int runStart = -1;
                for (int lx = 0; lx <= window.Width; lx++)
                {
                    bool solid = lx < window.Width && TdTiles.BlocksWalker(session.Tile(origin.X + lx, origin.Y + ly));
                    if (solid && runStart < 0) runStart = lx;
                    if (!solid && runStart >= 0)
                    {
                        walls.Add(new Rectangle((origin.X + runStart) * TdTiles.Size, (origin.Y + ly) * TdTiles.Size, (lx - runStart) * TdTiles.Size, TdTiles.Size));
                        runStart = -1;
                    }
                }
            }
            if (!NavigationFieldSystem.TryGetField(world, out var field))
            {
                field = new NavigationField();
                var holder = world.CreateEntity();
                world.AddComponent(holder, new NavigationFieldComponent(field));
            }
            field.SetLayout(walls, new Rectangle(window.X * TdTiles.Size, window.Y * TdTiles.Size, window.Width * TdTiles.Size, window.Height * TdTiles.Size));
        }
    }
}
