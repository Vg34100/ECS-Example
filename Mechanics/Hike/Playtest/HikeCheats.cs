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
    public static partial class HikeCheats
    {
        /// <summary>
        /// Named warp spots: every spot of <see cref="HikeWorldMap.Spots"/> (NPC names put you one tile beside them, in
        /// talking range), a few old aliases, and "marker:&lt;char&gt;" for the first marker with that char.
        /// </summary>
        public static Vector2? Spot(HikeGame game, string name)
        {
            var t = game.Terrain;
            (string spot, int dx) = name switch
            {
                "beach" => ("spawn", 0),
                "village" or "shop" => ("marla", -1),
                "cave" => ("mine", 0),
                "east" => ("pebble", -1),
                "dock" => ("ferris", -1),
                "odo" or "marla" or "nettle" or "wren" or "juniper" or "bram" or "kip" or "tansy" or "hollis" or "pebble" or "ferris" => (name, -1),
                "summit" => ("summit", -1),
                _ => (name, 0),
            };
            if (name.StartsWith("marker:") && name.Length > 7)
            {
                foreach (var m in t.Markers) if (m.Char == name[7]) return Ground(t, m.Foot);
                return null;
            }
            foreach (var (n, tile) in HikeWorldMap.Spots)
            {
                if (n != spot) continue;
                var foot = new Vector2((tile.X + dx) * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f, (tile.Y + 1) * HikeTerrain.TileSize);
                return t.TileAt(tile.X, tile.Y) == HikeTile.Water ? foot - new Vector2(0, 8) : Ground(t, foot);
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
            game.Progress.Seeds = Math.Clamp(seeds, 0, HikeContent.SeedTotal(game.Terrain));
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
    public sealed partial class HikeScenario
    {
        public bool SkipTitle;
        public string Warp;
        public HikeGear Gear;
        public int Seeds = -1, Coins = -1;
        public bool TutorialOff, ErrandsDone;
        /// <summary>look:off draws without the post-process stack (before/after stills).</summary>
        public bool LookOff;
        /// <summary>detail:off draws the round 2 terrain (before/after stills).</summary>
        public bool DetailOff;
        /// <summary>time:N sets the clock (0..1: .27 dawn, .5 noon, .75 dusk, .9 night); timefreeze keeps it there; timescale:N speeds it up.</summary>
        public float Time = -1f, TimeScale = 1f;
        public bool TimeFreeze;
        /// <summary>zoom:N holds the camera zoom (footage of the big island).</summary>
        public float Zoom = -1f;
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
                    case "look": s.LookOff = value == "off"; break;
                    case "detail": s.DetailOff = value == "off"; break;
                    case "time": float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.Time); break;
                    case "timefreeze": s.TimeFreeze = true; break;
                    case "timescale": float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.TimeScale); break;
                    case "lineup": s.Lineup = value == string.Empty ? "creatures" : value; s.SkipTitle = true; break;
                    case "zoom": float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.Zoom); break;
                    case "fishspot": case "journal": case "fishlog": case "journaldemo": s.ParseRound4Ui(key, value); break;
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
            game.TerrainDetail = !DetailOff;
            if (Time >= 0f) game.SetTimeOfDay(Time, false);
            if (TimeFreeze) game.FreezeTimeOfDay(true);
            if (TimeScale != 1f) game.DayLengthScale = TimeScale;
            if (Zoom > 0f) game.ZoomHold = Zoom;
            if (Lineup != null) HikeLineup.Build(world, game, Lineup);
            ApplyRound4Ui(world, game);
        }
    }
}
