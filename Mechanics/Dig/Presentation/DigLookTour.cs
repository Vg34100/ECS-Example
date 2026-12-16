using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Footage helpers for the look pass (scenario keys, '/'-separated): <c>uitour</c> walks every screen for UI stills
    /// (title, hub, a few seconds of play, the shop, pause, abandon, summary); <c>warp:topsoil|caverns|deep</c> drops
    /// the miner into an open pocket of that biome at the start of each run (no terrain edits), so close-up clips of
    /// every biome fit in ~30 s.
    /// </summary>
    public sealed class DigLookScenario
    {
        public bool UiTour { get; private set; }
        public DigBiome WarpBiome { get; private set; }

        public static DigLookScenario Parse(string scenario)
        {
            var result = new DigLookScenario();
            if (string.IsNullOrWhiteSpace(scenario)) return result;
            foreach (var raw in scenario.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = raw.Split(':', 2);
                string key = kv[0].Trim().ToLowerInvariant();
                string value = kv.Length > 1 ? kv[1].Trim().ToLowerInvariant() : string.Empty;
                if (key == "uitour") result.UiTour = true;
                if (key == "warp")
                    result.WarpBiome = value switch { "deep" or "magma" => DigBiomes.Deep, "caverns" or "stone" => DigBiomes.Caverns, "topsoil" => DigBiomes.Topsoil, _ => null };
            }
            return result;
        }

        /// <summary>An open spot (player-sized, floor under it) in <paramref name="biome"/>'s band, nearest the band's middle.</summary>
        public static bool TryFindPocket(in DigWorldComponent map, DigBiome biome, out Vector2 spot)
        {
            spot = default;
            float from = biome == DigBiomes.Deep ? DigBiomes.DeepStart + 0.04f : biome == DigBiomes.Caverns ? DigBiomes.CavernsStart + 0.04f : 0.05f;
            float to = biome == DigBiomes.Deep ? 0.95f : biome == DigBiomes.Caverns ? DigBiomes.DeepStart - 0.04f : DigBiomes.CavernsStart - 0.04f;
            int y0 = DigBiomes.BandStartY(from, map.SurfaceY, map.Height), y1 = DigBiomes.BandStartY(to, map.SurfaceY, map.Height);
            int midY = (y0 + y1) / 2, midX = map.Width / 2;
            float best = float.MaxValue;
            for (int y = y0; y < y1; y += 2)
                for (int x = 8; x < map.Width - 14; x += 2)
                {
                    var box = new Rectangle(x, y, 6, 10);
                    if (DigWorldUtils.CollidesWithTerrain(map, box)) continue;
                    if (!DigWorldUtils.IsSolid(map, x + 3, y + 10)) continue;
                    if (NearShop(map, x, y)) continue; // natural caves, not the shop room
                    // Some room around (a pocket, not a crack).
                    if (DigWorldUtils.CollidesWithTerrain(map, new Rectangle(x - 6, y - 6, 18, 16))) continue;
                    float score = Math.Abs(y - midY) * 0.5f + Math.Abs(x - midX);
                    if (score < best) { best = score; spot = new Vector2(x, y); }
                }
            return best < float.MaxValue;
        }

        private static bool NearShop(in DigWorldComponent map, int x, int y)
        {
            if (map.WallCells == null) return false;
            for (int yy = y - 40; yy <= y + 40; yy += 6)
                for (int xx = x - 50; xx <= x + 50; xx += 6)
                    if (xx >= 0 && yy >= 0 && xx < map.Width && yy < map.Height && map.WallCells[(yy * map.Width) + xx] == (byte)DigWallType.Shop) return true;
            return false;
        }

        public static void Warp(World world, DigBiome biome)
        {
            if (biome == null || !DigWorldUtils.TryGetWorld(world, out _, out var map) || !TryFindPocket(map, biome, out var spot)) return;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                world.AddComponent(e, new PositionComponent(spot.X, spot.Y));
                if (world.HasComponent<VelocityComponent>(e)) world.AddComponent(e, new VelocityComponent(0f, 0f));
                Console.WriteLine($"[dig-look] warp {biome.Name} -> {spot}");
                break;
            }
        }
    }

    /// <summary>Screen tour for UI stills (scenario key <c>uitour</c>). Plays with the inner bot for a few seconds in the run.</summary>
    public sealed class DigUiTourBot : IPlaytestBot
    {
        private readonly IPlaytestBot _inner;
        private DigScreen _last = (DigScreen)(-1);
        private float _since;
        private bool _shopOpened, _shopClosed, _paused;

        public DigUiTourBot(IPlaytestBot inner) { _inner = inner; }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            DigScreenComponent screen = default;
            bool found = false;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); found = true; break; }
            if (!found) return;
            if (screen.Screen != _last) { _last = screen.Screen; _since = time; }
            float t = time - _since;
            switch (screen.Screen)
            {
                case DigScreen.Title:
                    input.MousePosition = DigMenus.Row(DigScreen.Title, 0).Center.ToVector2() + new Vector2(0, 1);
                    if (t > 3.2f && ((int)(t * 4)) % 4 == 0) input.Tap(Keys.Enter);
                    break;
                case DigScreen.Hub:
                    input.MousePosition = DigMenus.Row(DigScreen.Hub, t < 1.2f ? 0 : 2).Center.ToVector2() + new Vector2(0, (int)(t * 2) % 2);
                    if (t > 3.8f) input.Click(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex).Center.ToVector2());
                    break;
                case DigScreen.Run:
                    StepRun(world, screen, time, deltaTime, t, input);
                    break;
                default:
                    break; // summary / win: hold for the still
            }
        }

        private void StepRun(World world, DigScreenComponent screen, float time, float deltaTime, float t, BotInput input)
        {
            if (t < 6.5f) { _inner?.Step(world, time, deltaTime, input); return; }
            if (!_shopOpened)
            {
                _shopOpened = true;
                foreach (var e in world.Query<DigShopCounterComponent, PositionComponent>().ToList())
                {
                    // Just right of the counter (the keeper stands at its left), feet on the floor: (pos.X - 9, pos.Y - 2) below.
                    var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(world.GetComponent<ColliderComponent>(e).Bounds.Width + 11f, -4f);
                    foreach (var p in world.Query<DigPlayerComponent, PositionComponent>())
                    {
                        world.AddComponent(p, new PositionComponent(pos.X - 9f, pos.Y - 2f));
                        if (world.HasComponent<VelocityComponent>(p)) world.AddComponent(p, new VelocityComponent(0f, 0f));
                        break;
                    }
                    break;
                }
                return;
            }
            if (t > 6.9f && t < 7.0f) input.Tap(Keys.F);
            if (t > 6.95f && t < 7.6f && !ShopOpen(world) && ((int)(t * 20)) % 4 == 0) input.Tap(Keys.F);
            if (t > 8.2f && t < 8.4f) input.Tap(Keys.D); // browse to the next ware
            if (t > 10.5f && !_shopClosed) { _shopClosed = true; if (ShopOpen(world)) input.Tap(Keys.Escape); return; }
            if (t > 11.2f && !_paused && !screen.Paused) { _paused = true; input.Tap(Keys.Escape); return; }
            if (screen.Paused)
            {
                input.MousePosition = DigMenus.PauseRow(1).Center.ToVector2();
                if (t > 14.5f) input.Click(DigMenus.PauseRow(1).Center.ToVector2());
            }
        }

        private static bool ShopOpen(World world)
        {
            foreach (var e in world.Query<ECS_Base.Mechanics.UI.Components.UIModalStateComponent>())
            {
                var m = world.GetComponent<ECS_Base.Mechanics.UI.Components.UIModalStateComponent>(e);
                if (m.ScreenId == "Shop") return m.IsOpen;
            }
            return false;
        }
    }
}
