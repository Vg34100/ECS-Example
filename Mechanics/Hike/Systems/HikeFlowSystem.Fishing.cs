using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Fishing.Data;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Round 4 fishing glue: a fishing spot ('g') opens the shared <see cref="FishingSession"/> over the real water in
    /// front of it. Moss stands at the edge, aims with up/down, holds {Jump} to charge and releases to cast; the
    /// session runs the fish, bites and the reel fight; this file turns its events into sounds, pop-ups, catches,
    /// coins and Ferris's errand.
    /// </summary>
    public sealed partial class HikeFlowSystem
    {
        /// <summary>Fishing spots farther than this (px) from Moss are not used by <see cref="StartFishing(HikeGame)"/>.</summary>
        public const float FishSpotSearch = 12f * HikeTerrain.TileSize;
        public const float FishCaughtCardSeconds = 2.4f, FishLostCardSeconds = 1.5f;

        /// <summary>Ferris's talk: fish from the spot nearest Moss (his dock).</summary>
        public static void StartFishing(HikeGame game)
        {
            if (!game.HasPlayer) { game.SetMode(HikeMode.Play); return; }
            var center = game.PlayerBody.Center;
            HikeMarkerSpot best = default;
            float bestD = FishSpotSearch;
            bool found = false;
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.FishingSpot) continue;
                float d = Vector2.Distance(spot.Foot, center);
                if (d < bestD) { bestD = d; best = spot; found = true; }
            }
            if (!found) { game.SetMode(HikeMode.Play); return; }
            StartFishingAt(game.World, game, best);
        }

        /// <summary>Opens fishing at a spot: Moss stands on it facing the water, a session starts over that water.</summary>
        public static bool StartFishingAt(World world, HikeGame game, HikeMarkerSpot spot)
        {
            var water = FishingWaterFor(game.Terrain, spot, out int facing);
            if (water == null || !game.HasPlayer) return false;
            var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            var foot = spot.Foot;
            body.Pixel = new Point((int)foot.X - body.Box.Width / 2, (int)foot.Y - body.Box.Height);
            body.Velocity = Vector2.Zero;
            body.Remainder = Vector2.Zero;
            body.Facing = facing;
            world.AddComponent(game.Player, body);
            game.FishSpot = spot;
            game.FishRegion = HikeContent.RegionAt(spot.Tile.X, spot.Tile.Y).Name;
            bool night = HikeFish.IsNight(game.TimeOfDay);
            var pool = HikeFish.Pool(game.FishRegion, night, game.Progress.Has(HikeFishGear.Lure));
            game.Fishing = new FishingSession(water, RodTip(body), facing, HikeFishGear.Tuning(game.Progress), pool, WorldRandom.Get(world));
            game.FishResultTime = 0f;
            game.FishPop = null;
            game.Lookout = default;
            game.SetMode(HikeMode.Fishing);
            game.Sounds.Play(HikeSound.Confirm);
            return true;
        }

        /// <summary>Where the rod tip is for a hero body (in front of and above Moss).</summary>
        public static Vector2 RodTip(SideScrollerBodyComponent body) => body.Center + new Vector2(body.Facing * 15f, -22f);

        /// <summary>
        /// The water in front of a fishing spot: the open surface row nearest below it on the side with more water,
        /// as wide as that surface runs (under a dock too), as deep as the water goes (capped). Null if there is none.
        /// </summary>
        public static FishingWater FishingWaterFor(HikeTerrain t, HikeMarkerSpot spot, out int facing)
        {
            facing = 1;
            int bestScore = 0, bestSurface = -1;
            foreach (int dir in new[] { 1, -1 })
            {
                int surface = int.MaxValue;
                for (int k = 1; k <= 10; k++)
                {
                    int x = spot.Tile.X + dir * k;
                    int top = WaterTop(t, x, spot.Tile.Y + 1, spot.Tile.Y + 9);
                    if (top >= 0) surface = Math.Min(surface, top);
                }
                if (surface == int.MaxValue) continue;
                int score = 0;
                for (int k = 1; k <= 10; k++)
                    if (OpenWater(t, spot.Tile.X + dir * k, surface)) score++;
                if (score > bestScore) { bestScore = score; bestSurface = surface; facing = dir; }
            }
            if (bestScore < 2) return null;
            int s = bestSurface;
            // Run of surface tiles in the facing direction, from the first one.
            int first = spot.Tile.X + facing;
            while (!OpenWater(t, first, s) && Math.Abs(first - spot.Tile.X) <= 10) first += facing;
            int a = first, b = first;
            while (OpenWater(t, b + facing, s) && Math.Abs(b + facing - spot.Tile.X) <= 16) b += facing;
            while (OpenWater(t, a - facing, s) && Math.Abs(a - facing - spot.Tile.X) <= 4) a -= facing;
            int x0 = Math.Min(a, b), x1 = Math.Max(a, b);
            int bottom = s;
            int mid = (x0 + x1) / 2;
            while (bottom + 1 < t.TilesHigh && bottom - s < 7 && t.TileAt(mid, bottom + 1) == HikeTile.Water) bottom++;
            const int ts = HikeTerrain.TileSize;
            return new FishingWater
            {
                Left = x0 * ts, Right = (x1 + 1) * ts, Surface = s * ts + 2f, Bottom = (bottom + 1) * ts - 2f,
                Contains = p => t.TileAtPixel((int)p.X, (int)p.Y) == HikeTile.Water,
                Blocked = p => t.IsSolid((int)p.X, (int)p.Y),
            };
        }

        private static bool OpenWater(HikeTerrain t, int x, int y) =>
            t.TileAt(x, y) == HikeTile.Water && !HikeLegend.IsSolidTile(t.TileAt(x, y - 1)) && t.TileAt(x, y - 1) != HikeTile.Water;

        private static int WaterTop(HikeTerrain t, int x, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                var tile = t.TileAt(x, y);
                if (tile == HikeTile.Water) return OpenWater(t, x, y) ? y : -1;
                if (HikeLegend.IsSolidTile(tile)) return -1;
            }
            return -1;
        }

        /// <summary>The input the session sees this frame ({Jump} is the fishing button, up/down aim).</summary>
        public static FishingInput FishingInputFor(HikeGame game)
        {
            if (game.ModeTime < .3f || game.FishResultTime > 0f) return default;
            return new FishingInput
            {
                Held = game.Down(HikeControls.Jump),
                Pressed = game.Pressed(HikeControls.Jump),
                Aim = (game.Down(HikeControls.Up) ? 1f : 0f) - (game.Down(HikeControls.Down) ? 1f : 0f),
            };
        }

        private void Fishing(World world, HikeGame game, float dt)
        {
            var session = game.Fishing;
            if (session == null) { game.SetMode(HikeMode.Play); return; }
            bool canLeave = session.State != FishingState.Hooked;
            if (game.MenuBack && canLeave) { StopFishing(game); return; }
            game.FishPopTime = Math.Max(0f, game.FishPopTime - dt);
            if (game.HasPlayer) session.SetRod(RodTip(game.PlayerBody), game.PlayerBody.Facing);

            if (game.FishResultTime > 0f)
            {
                game.FishResultTime -= dt;
                session.Step(dt, default);
                bool skip = game.MenuConfirm && game.FishResultLength - game.FishResultTime > .6f;
                if (game.FishResultTime > 0f && !skip) return;
                game.FishResultTime = 0f;
                if (!game.Progress.Has(HikeFlags.FishingDone) && game.Progress.FishCaught >= HikeTuning.FishNeeded && FerrisNear(game))
                {
                    StopFishing(game);
                    OpenTalk(world, game, 4); // Ferris hands over the goggles
                    return;
                }
                session.Reset();
                return;
            }

            session.Step(dt, FishingInputFor(game));
            var e = session.Events;
            if ((e & FishingEvents.Cast) != 0) game.Sounds.Play(HikeSound.Jump, .5f, .4f);
            if ((e & FishingEvents.Splash) != 0) { game.Sounds.Play(HikeSound.Splash, .7f); game.Burst(session.Lure, new Color(210, 236, 255), 8, 50f, .4f, 200f); }
            if ((e & FishingEvents.Twitch) != 0) game.Sounds.Play(HikeSound.Swim, .35f, .3f);
            if ((e & FishingEvents.Nibble) != 0) { game.Sounds.Play(HikeSound.Ui, .5f, -.2f); Pop(game, "NIBBLE"); }
            if ((e & FishingEvents.Bite) != 0) { game.Sounds.Play(HikeSound.Fish); Pop(game, "BITE!"); game.Burst(session.Lure, new Color(220, 240, 255), 10, 70f, .4f, 220f); }
            if ((e & FishingEvents.TooEarly) != 0) { game.Sounds.Play(HikeSound.Lose, .4f); Pop(game, "TOO EARLY"); }
            if ((e & FishingEvents.TooLate) != 0) { game.Sounds.Play(HikeSound.Lose, .4f); Pop(game, "IT TOOK THE BAIT"); }
            if ((e & FishingEvents.Hooked) != 0) { game.Sounds.Play(HikeSound.Confirm); Pop(game, "HOOKED!"); game.Shake = Math.Max(game.Shake, 1.5f); }
            if ((e & FishingEvents.BurstTell) != 0) game.Burst(session.Lure, new Color(220, 240, 255), 6, 40f, .3f, 200f);
            if ((e & FishingEvents.Burst) != 0) { game.Sounds.Play(HikeSound.Splash, .5f, .3f); game.Shake = Math.Max(game.Shake, 1.2f); }
            if ((e & FishingEvents.MissedWater) != 0) Result(game, null, "MISSED THE WATER", "Aim lower or cast softer.", FishLostCardSeconds, HikeSound.Lose);
            if ((e & FishingEvents.Snapped) != 0) Result(game, null, "THE LINE SNAPPED", "Let go of the reel when the fish pulls.", FishLostCardSeconds, HikeSound.Lose);
            if ((e & FishingEvents.Escaped) != 0) Result(game, null, "IT GOT AWAY", "Keep the line tight. Reel between the pulls.", FishLostCardSeconds, HikeSound.Lose);
            if ((e & FishingEvents.Caught) != 0) Catch(game, session.CaughtSpecies?.Id, session.CaughtSize);
        }

        private static void Pop(HikeGame game, string text) { game.FishPop = text; game.FishPopTime = 1f; }

        private static void Result(HikeGame game, HikeFishInfo fish, string title, string line, float seconds, HikeSound sound)
        {
            game.FishResultFish = fish;
            game.FishResultTitle = title;
            game.FishResultLine = line;
            game.FishResultNew = false;
            game.FishResultTime = seconds;
            game.FishResultLength = seconds;
            game.Sounds.Play(sound);
        }

        /// <summary>Counts a catch: total, the fish log ("NEW!" on a first), Ferris's errand or his pay. Returns the coins paid.</summary>
        public static int RecordCatch(HikeProgress p, HikeFishInfo fish, out bool isNew)
        {
            isNew = false;
            if (fish == null) return 0;
            p.FishLog.TryGetValue(fish.Id, out int n);
            isNew = n == 0;
            p.FishLog[fish.Id] = n + 1;
            bool paid = p.Has(HikeFlags.FishingDone);
            p.FishCaught++;
            if (!paid) return 0;
            p.Coins += fish.Coins;
            return fish.Coins;
        }

        private static void Catch(HikeGame game, string id, float size)
        {
            var fish = HikeFish.Of(id);
            int coins = RecordCatch(game.Progress, fish, out bool isNew);
            string line;
            if (coins > 0) line = $"{size:0} CM.  +{coins} COIN{(coins == 1 ? "" : "S")}";
            else if (!game.Progress.Has(HikeFlags.FishingDone))
                line = game.Progress.FishCaught >= HikeTuning.FishNeeded ? $"{size:0} CM.  SHOW FERRIS YOUR CATCH" : $"{size:0} CM.  {game.Progress.FishCaught} OF {HikeTuning.FishNeeded} FOR FERRIS";
            else line = $"{size:0} CM";
            Result(game, fish, "CAUGHT A " + (fish?.Name ?? "FISH"), line, FishCaughtCardSeconds, HikeSound.Win);
            game.FishResultNew = isNew;
            game.Burst(game.Fishing.ReelPoint, new Color(255, 230, 150), 14, 90f, .6f, 200f);
            game.Save();
        }

        private static bool FerrisNear(HikeGame game)
        {
            foreach (var m in game.Terrain.Markers)
                if (m.Kind == HikeMarker.Npc && HikeLegend.NpcId(m.Char) == 4 && Vector2.Distance(m.Foot, game.FishSpot.Foot) < 8 * HikeTerrain.TileSize)
                    return true;
            return false;
        }

        public static void StopFishing(HikeGame game)
        {
            game.Fishing = null;
            game.FishResultTime = 0f;
            game.SetMode(HikeMode.Play);
            game.Save();
        }
    }
}
