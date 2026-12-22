using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Tutorial.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>Footage and test helpers: warp, give gear/seeds/coins, skip the tutorial. Never used by normal play.</summary>
    public static class HikeCheats
    {
        /// <summary>Named warp spots: a marker char (first match, or the n-th with "c#n") and a pixel offset.</summary>
        public static Vector2? Spot(HikeGame game, string name)
        {
            var t = game.Terrain;
            Vector2? Marker(char c, float dx = 0f)
            {
                foreach (var m in t.Markers) if (m.Char == c) return Ground(t, m.Foot + new Vector2(dx, 0f));
                return null;
            }
            switch (name)
            {
                case "beach": case "spawn": return Marker('S');
                case "odo": return Marker('1', -30);
                case "village": return Marker('2', -40);
                case "shop": case "marla": return Marker('2', -24);
                case "nettle": return Marker('3', -24);
                case "face": return FaceBase(t);
                case "forest": return Marker('5', 30);
                case "juniper": return Marker('5', -24);
                case "kip": return Marker('7', -24);
                case "updraft": return Marker('7', 70);
                case "crack": return CrackFloor(t);
                case "hollow": return Marker('Q', 70);
                case "cave": return Marker('6', -40);
                case "bram": return Marker('6', -24);
                case "terrace": return Marker('F', 20);
                case "chimney": return Chimney(t);
                case "summit": return Marker('T', -40);
                case "east": return Marker('8', -24);
                case "dock": case "ferris": return Marker('4', -24);
                case "sea": return Sea(t);
                case "kite": return Marker('K', -10);
            }
            return null;
        }

        /// <summary>Drops a point onto the first solid pixel below it (from a little above, so a marker on a slope works).</summary>
        public static Vector2 Ground(HikeTerrain t, Vector2 at)
        {
            int x = (int)at.X;
            int y = Math.Max(0, (int)at.Y - 40);
            while (y < t.Height - 1 && !t.IsSolid(x, y) && !t.Has(x, y, HikeTerrain.OneWay)) y++;
            // Already inside rock at the start: climb out.
            while (y > 0 && t.IsSolid(x, y - 1)) y--;
            return new Vector2(x, y);
        }

        /// <summary>The ledge under the climbable village face (the rock step east of Nettle).</summary>
        private static Vector2 FaceBase(HikeTerrain t)
        {
            var nettle = t.Markers.First(m => m.Char == '3').Foot;
            return Ground(t, nettle + new Vector2(2 * HikeTerrain.TileSize, -HikeTerrain.TileSize));
        }

        private static Vector2 CrackFloor(HikeTerrain t)
        {
            for (int ty = 0; ty < t.TilesHigh; ty++)
                for (int tx = 0; tx < t.TilesWide; tx++)
                    if (t.TileAt(tx, ty) == HikeTile.CrackFloor && !HikeLegend.IsSolidTile(t.TileAt(tx, ty - 1)) && ty < 40)
                        return new Vector2(tx * HikeTerrain.TileSize + 16, ty * HikeTerrain.TileSize);
            return Vector2.Zero;
        }

        private static Vector2 Chimney(HikeTerrain t)
        {
            // The chimney: the narrow gap in the massif under the summit (floor of the tunnel past the dash wall).
            var summit = t.Markers.First(m => m.Kind == HikeMarker.Summit).Tile;
            for (int tx = summit.X - 12; tx < summit.X; tx++)
            {
                for (int ty = 9; ty < 17; ty++)
                {
                    if (HikeLegend.IsSolidTile(t.TileAt(tx, ty)) || !HikeLegend.IsSolidTile(t.TileAt(tx - 1, ty)) || !HikeLegend.IsSolidTile(t.TileAt(tx + 2, ty))) goto next;
                }
                return Ground(t, new Vector2(tx * HikeTerrain.TileSize + 6, 17 * HikeTerrain.TileSize));
            next:;
            }
            return Ground(t, new Vector2(70 * HikeTerrain.TileSize + 6, 17 * HikeTerrain.TileSize));
        }

        private static Vector2 Sea(HikeTerrain t)
        {
            var ferris = t.Markers.First(m => m.Char == '4').Tile;
            return new Vector2((ferris.X - 6) * HikeTerrain.TileSize, (ferris.Y + 4) * HikeTerrain.TileSize);
        }

        public static void Warp(World world, HikeGame game, Vector2 foot, int facing = 1)
        {
            if (!game.HasPlayer) return;
            var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            body.Pixel = new Point((int)foot.X - body.Box.Width / 2, (int)foot.Y - body.Box.Height);
            body.Remainder = Vector2.Zero;
            body.Velocity = Vector2.Zero;
            var grid = game.Terrain.Grid;
            for (int k = 0; k < 64 && ECS_Base.Mechanics.PixelTerrain.Systems.PixelMover.Overlaps(grid, body.Pixel, body.Box); k++) body.Pixel.Y--;
            world.AddComponent(game.Player, body);
            var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
            moves.Move = SideMove.None;
            world.AddComponent(game.Player, moves);
            body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            body.Facing = facing;
            body.Grounded = false;
            world.AddComponent(game.Player, body);
            world.AddComponent(game.Player, new SideSafeGroundComponent { Pixel = body.Pixel, Valid = true });
            game.Camera = body.Center;
            game.CameraSnap = true;
        }

        public static bool Warp(World world, HikeGame game, string name, int facing = 1)
        {
            var at = Spot(game, name);
            if (!at.HasValue) return false;
            Warp(world, game, at.Value, facing);
            return true;
        }

        public static void GiveGear(World world, HikeGame game, HikeGear gear)
        {
            game.Progress.GiveGear(gear);
            HikeWorldBuilder.SyncPlayerToProgress(world, game);
        }

        public static void SetSeeds(World world, HikeGame game, int seeds)
        {
            game.Progress.Seeds = Math.Clamp(seeds, 0, 6);
            HikeWorldBuilder.SyncPlayerToProgress(world, game);
        }

        public static void SkipTutorial(World world, HikeGame game)
        {
            game.Progress.Set(HikeFlags.TutorialDone);
            foreach (var e in world.Query<TutorialSequenceComponent>().ToList())
            {
                var seq = world.GetComponent<TutorialSequenceComponent>(e);
                seq.Finished = true;
                world.AddComponent(e, seq);
            }
        }

        public static HikeGear ParseGear(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            if (text == "all") return HikeGear.All;
            HikeGear a = 0;
            foreach (var part in text.Split('+'))
                a |= part switch
                {
                    "climb" or "claws" => HikeGear.Climb,
                    "glide" or "cape" => HikeGear.Glide,
                    "swim" or "goggles" => HikeGear.Swim,
                    "pound" or "boots" => HikeGear.Pound,
                    "dash" or "charm" => HikeGear.Dash,
                    _ => 0,
                };
            return a;
        }
    }

    /// <summary>
    /// --scenario keys (joined with '/'): skip:title, warp:&lt;spot&gt;, gear:all|climb+glide+swim+pound+dash, seeds:N,
    /// coins:N, tutorial:off, errands:done, fresh. Spots: see <see cref="HikeCheats.Spot"/>.
    /// </summary>
    public sealed class HikeScenario
    {
        public bool SkipTitle;
        public string Warp;
        public HikeGear Gear;
        public int Seeds = -1, Coins = -1;
        public bool TutorialOff, ErrandsDone;
        public string Raw = string.Empty;

        public static HikeScenario Parse(string text)
        {
            var s = new HikeScenario { Raw = text ?? string.Empty };
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':', 2);
                string key = kv[0].Trim().ToLowerInvariant(), value = kv.Length > 1 ? kv[1].Trim().ToLowerInvariant() : string.Empty;
                switch (key)
                {
                    case "skip": s.SkipTitle = value == "title" || value == string.Empty; break;
                    case "warp": s.Warp = value; s.SkipTitle = true; break;
                    case "gear": s.Gear = HikeCheats.ParseGear(value); break;
                    case "seeds": int.TryParse(value, out s.Seeds); break;
                    case "coins": int.TryParse(value, out s.Coins); break;
                    case "tutorial": s.TutorialOff = value == "off"; break;
                    case "errands": s.ErrandsDone = value == "done"; break;
                }
            }
            return s;
        }

        /// <summary>Applied once to a freshly built play world.</summary>
        public void Apply(World world, HikeGame game)
        {
            if (!game.HasPlayer) return;
            if (Gear != 0) HikeCheats.GiveGear(world, game, Gear);
            if (Seeds >= 0) HikeCheats.SetSeeds(world, game, Seeds);
            if (Coins >= 0) game.Progress.Coins = Coins;
            if (TutorialOff || Warp != null) HikeCheats.SkipTutorial(world, game);
            if (ErrandsDone)
                foreach (var f in new[] { HikeFlags.LunchDelivered, HikeFlags.SpoolDelivered, HikeFlags.KiteDelivered, HikeFlags.RaceWon, HikeFlags.FishingDone })
                    game.Progress.Set(f);
            if (Warp != null) HikeCheats.Warp(world, game, Warp);
        }
    }
}
