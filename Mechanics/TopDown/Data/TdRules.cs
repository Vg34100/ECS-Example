using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.Progression.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// THORNVALE's progression rules on the session (no entities, no drawing): rewards, locks and keys, the shop,
    /// what blasts / dashes / swords open in the map. Systems call these; tests drive them directly.
    /// </summary>
    public static class TdRules
    {
        /// <summary>Applies a reward id to the save ("seeds", "key", "glints:30"...). Returns false for unknown ids.</summary>
        public static bool Give(TdSession session, string id)
        {
            var save = session.Save;
            var (kind, amount) = TdText.Parse(id);
            switch (kind)
            {
                case "seeds":
                    save.HasSeeds = true;
                    save.Seeds = Math.Max(save.Seeds, TdTuning.SeedsStart);
                    return true;
                case "seedrefill":
                    save.Seeds = Math.Min(save.SeedsMax, save.Seeds + Math.Max(1, amount));
                    return true;
                case "boots": save.HasBoots = true; return true;
                case "heft":
                case "swap":
                case "bind":
                    if (!save.Tools.Contains(kind)) save.Tools.Add(kind);
                    save.EquippedTool = kind;
                    return true;
                case "hook": save.HasHook = true; return true;
                case "key": save.Keys().AddSmall(session.Area?.Dungeon ?? "none"); return true;
                case "greatkey": save.Keys().AddGreat(session.Area?.Dungeon ?? "none"); return true;
                case "piece":
                {
                    int pieces = save.HeartPieces, hearts = save.Hearts;
                    bool completed = PieceCollection.AddPiece(ref pieces, ref hearts, TdTuning.PiecesPerHeart);
                    save.HeartPieces = pieces;
                    save.Hearts = hearts;
                    if (completed) save.Health = save.MaxHealth;
                    return true;
                }
                case "container":
                    save.Hearts++;
                    save.Health = save.MaxHealth;
                    return true;
                case "stone": save.Wardstones++; return true;
                case "glints":
                {
                    int balance = save.Glints;
                    CurrencyWallet.Earn(ref balance, Math.Max(0, amount));
                    save.Glints = Math.Min(999, balance);
                    return true;
                }
                case "tonic": save.Health = save.MaxHealth; return true;
                case "heart": save.Health = Math.Min(save.MaxHealth, save.Health + Math.Max(1, amount)); return true;
            }
            return false;
        }

        /// <summary>Items that pose with a banner (keys and glints just pop a toast).</summary>
        public static bool IsBigItem(string id)
        {
            var (kind, _) = TdText.Parse(id);
            return kind is "seeds" or "boots" or "hook" or "greatkey" or "piece" or "container" or "stone" or "heft" or "swap" or "bind";
        }

        public enum OpenResult { Nothing, Opened, NeedKey, NeedGreatKey }

        /// <summary>Tries to open the locked / great door at <paramref name="tile"/> (and the door tiles joined to it).</summary>
        public static OpenResult TryOpenDoor(TdSession session, Point tile)
        {
            char c = session.Tile(tile);
            var keys = session.Save.Keys();
            string dungeon = session.Area?.Dungeon ?? "none";
            if (c == TdTiles.Locked)
            {
                if (!keys.TryUseSmall(dungeon)) return OpenResult.NeedKey;
            }
            else if (c == TdTiles.GreatDoor)
            {
                if (!keys.HasGreat(dungeon)) return OpenResult.NeedGreatKey;
            }
            else return OpenResult.Nothing;
            foreach (var p in Connected(session, tile, c)) OpenTile(session, p);
            return OpenResult.Opened;
        }

        /// <summary>All tiles of the same char joined to <paramref name="start"/> (4-way).</summary>
        public static List<Point> Connected(TdSession session, Point start, char c)
        {
            var result = new List<Point>();
            var seen = new HashSet<Point> { start };
            var queue = new Queue<Point>();
            queue.Enqueue(start);
            while (queue.Count > 0 && result.Count < 64)
            {
                var p = queue.Dequeue();
                if (session.Tile(p) != c) continue;
                result.Add(p);
                foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                {
                    var n = new Point(p.X + d.X, p.Y + d.Y);
                    if (seen.Add(n)) queue.Enqueue(n);
                }
            }
            return result;
        }

        /// <summary>Opens one tile for good (flagged in the save): doors, cracked walls, brittle rock, bush stairs.</summary>
        public static void OpenTile(TdSession session, Point tile)
        {
            char c = session.Tile(tile);
            session.SetTile(tile, TdTiles.Opened(c));
            if (c is TdTiles.Locked or TdTiles.GreatDoor or TdTiles.Cracked or TdTiles.Brittle or TdTiles.BushStairs)
                session.SetFlag(session.FlagKey("open", tile));
        }

        /// <summary>Cracked stone within reach of a blast opens. Returns the opened tiles.</summary>
        public static List<Point> Blast(TdSession session, Vector2 center, float radius)
        {
            var opened = new List<Point>();
            var c0 = TdSession.TileAt(center);
            int r = (int)Math.Ceiling(radius / TdTiles.Size) + 1;
            for (int y = c0.Y - r; y <= c0.Y + r; y++)
                for (int x = c0.X - r; x <= c0.X + r; x++)
                {
                    var p = new Point(x, y);
                    if (session.Tile(p) != TdTiles.Cracked) continue;
                    if (DistanceToTile(center, p) > radius) continue;
                    opened.Add(p);
                }
            // A cracked wall is one piece: blowing one tile opens the joined cracked tiles too (doorways are 2 wide).
            var all = new HashSet<Point>();
            foreach (var p in opened) foreach (var q in Connected(session, p, TdTiles.Cracked)) all.Add(q);
            foreach (var p in all) OpenTile(session, p);
            return new List<Point>(all);
        }

        /// <summary>Unlit switches whose tile is within <paramref name="radius"/> of <paramref name="center"/>.</summary>
        public static List<Point> SwitchesInReach(TdSession session, Vector2 center, float radius)
        {
            var found = new List<Point>();
            var c0 = TdSession.TileAt(center);
            int r = (int)Math.Ceiling(radius / TdTiles.Size) + 1;
            for (int y = c0.Y - r; y <= c0.Y + r; y++)
                for (int x = c0.X - r; x <= c0.X + r; x++)
                {
                    var p = new Point(x, y);
                    if (session.Tile(p) == TdTiles.Switch && DistanceToTile(center, p) <= radius) found.Add(p);
                }
            return found;
        }

        public static float DistanceToTile(Vector2 point, Point tile)
        {
            var rect = new Rectangle(tile.X * TdTiles.Size, tile.Y * TdTiles.Size, TdTiles.Size, TdTiles.Size);
            float dx = Math.Max(Math.Max(rect.Left - point.X, 0f), point.X - rect.Right);
            float dy = Math.Max(Math.Max(rect.Top - point.Y, 0f), point.Y - rect.Bottom);
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Brittle rock touched by a dash breaks (with the joined brittle tiles in a 1-tile reach).</summary>
        public static bool Smash(TdSession session, Point tile)
        {
            if (session.Tile(tile) != TdTiles.Brittle) return false;
            OpenTile(session, tile);
            return true;
        }

        /// <summary>Sword cut. Returns the char that was cut ('\0' = nothing).</summary>
        public static char Cut(TdSession session, Point tile)
        {
            char c = session.Tile(tile);
            if (!TdTiles.IsCuttable(c)) return '\0';
            OpenTile(session, tile);
            if (c != TdTiles.BushStairs) session.SetTile(tile, TdTiles.Floor);
            return c;
        }

        /// <summary>Opens a chest: flags it, returns its contents (null if already open / not a chest).</summary>
        public static string OpenChest(TdSession session, Point tile)
        {
            if (session.Tile(tile) != TdTiles.Chest) return null;
            session.SetTile(tile, TdTiles.ChestOpen);
            session.SetFlag(session.FlagKey("chest", tile));
            return session.Chests.TryGetValue(tile, out var contents) ? contents : "glints:5";
        }

        public static (string kind, int price) ParseWare(string ware)
        {
            var (kind, price) = TdText.Parse(ware);
            return (kind, price);
        }

        /// <summary>Is a ware still on sale (one-off wares vanish once bought)?</summary>
        public static bool WareAvailable(TdSession session, Point tile, string ware)
        {
            var (kind, _) = ParseWare(ware);
            if (kind == "boots") return !session.Save.HasBoots;
            if (kind == "piece") return !session.Has(session.FlagKey("bought", tile));
            return true;
        }

        public enum BuyResult { Bought, TooPoor, SoldOut, NotNeeded }

        public static BuyResult TryBuy(TdSession session, Point tile, string ware)
        {
            var (kind, price) = ParseWare(ware);
            if (!WareAvailable(session, tile, ware)) return BuyResult.SoldOut;
            if (kind == "tonic" && session.Save.Health >= session.Save.MaxHealth) return BuyResult.NotNeeded;
            int balance = session.Save.Glints;
            if (!CurrencyWallet.TrySpend(ref balance, price)) return BuyResult.TooPoor;
            session.Save.Glints = balance;
            Give(session, kind);
            if (kind == "piece") session.SetFlag(session.FlagKey("bought", tile));
            return BuyResult.Bought;
        }

        /// <summary>Hit a switch: flips it on for good and opens the room's switch shutters.</summary>
        public static bool HitSwitch(TdSession session, Point tile)
        {
            if (session.Tile(tile) != TdTiles.Switch) return false;
            var room = TdAreaDef.RoomOfTile(tile);
            session.SetFlag(session.RoomKey("switch", room));
            session.SetTile(tile, TdTiles.SwitchOn);
            var rect = new Rectangle(room.X * TdTiles.RoomW, room.Y * TdTiles.RoomH, TdTiles.RoomW, TdTiles.RoomH);
            for (int y = rect.Top; y < rect.Bottom; y++)
                for (int x = rect.Left; x < rect.Right; x++)
                    if (session.Tile(x, y) == TdTiles.Shutter) session.SetTile(new Point(x, y), TdTiles.ShutterOpen);
            return true;
        }

        /// <summary>Closes (true) or opens the edge shutters of a room.</summary>
        public static void SetEdgeShutters(TdSession session, Point room, bool closed)
        {
            if (session.Area == null || !session.Area.Rooms.TryGetValue(room, out var def)) return;
            for (int ly = 0; ly < TdTiles.RoomH; ly++)
                for (int lx = 0; lx < TdTiles.RoomW; lx++)
                {
                    bool edge = lx == 0 || ly == 0 || lx == TdTiles.RoomW - 1 || ly == TdTiles.RoomH - 1;
                    if (!edge || def.Rows[ly][lx] != TdTiles.Shutter) continue;
                    session.SetTile(new Point(room.X * TdTiles.RoomW + lx, room.Y * TdTiles.RoomH + ly), closed ? TdTiles.Shutter : TdTiles.ShutterOpen);
                }
        }

        public static bool RoomHasEdgeShutters(TdSession session, Point room)
        {
            if (session.Area == null || !session.Area.Rooms.TryGetValue(room, out var def)) return false;
            for (int ly = 0; ly < TdTiles.RoomH; ly++)
                for (int lx = 0; lx < TdTiles.RoomW; lx++)
                {
                    bool edge = lx == 0 || ly == 0 || lx == TdTiles.RoomW - 1 || ly == TdTiles.RoomH - 1;
                    if (edge && def.Rows[ly][lx] == TdTiles.Shutter) return true;
                }
            return false;
        }

        /// <summary>NEXT TOOL: equips the tool after the current one (in the order found). False with fewer than two tools.</summary>
        public static bool NextTool(TdSave save)
        {
            if (save.Tools.Count < 2) return false;
            int i = save.Tools.IndexOf(save.EquippedTool);
            save.EquippedTool = save.Tools[(i + 1) % save.Tools.Count];
            return true;
        }

        /// <summary>Player damage in half hearts; returns true if it was fatal.</summary>
        public static bool Hurt(TdSave save, int halfHearts)
        {
            save.Health = Math.Max(0, save.Health - Math.Max(0, halfHearts));
            return save.Health <= 0;
        }
    }
}
