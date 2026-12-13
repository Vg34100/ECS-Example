using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Footage-only Dig bot: plays a whole loop. Title: PLAY. Hub: buys what it can afford, START SHIFT. Run: digs
    /// down and sideways toward ore it can see (pickaxe, drill bursts, the odd bomb), dropping breadcrumbs; after
    /// <c>divefor</c> seconds (or a full satchel) it walks its own tunnel home and EXTRACTs at the lift (DIVE: keeps
    /// going and picks perks). Summary / win: confirms. Bot <c>abandon</c> pauses mid-run and abandons (death-style
    /// summary). Not a balance or AI test.
    /// </summary>
    public sealed class DigPlaytestBot : IPlaytestBot
    {
        private readonly string _name;
        private readonly DigPlaytestScenario _scenario;
        private DigScreen _lastScreen = (DigScreen)(-1);
        private float _screenStart;
        private float _runStart;
        private readonly List<Vector2> _crumbs = new List<Vector2>();
        private bool _returning;
        private float _lastX, _lastY, _stuck, _nextJump, _nextBomb;
        private int _bought;
        private bool _paused;

        public DigPlaytestBot(string name = "default", DigPlaytestScenario scenario = null)
        {
            _name = name ?? "default";
            _scenario = scenario ?? new DigPlaytestScenario();
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            DigScreenComponent screen = default;
            bool found = false;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); found = true; break; }
            if (!found) return;
            if (screen.Screen != _lastScreen)
            {
                _lastScreen = screen.Screen;
                _screenStart = time;
                if (screen.Screen == DigScreen.Run) { _runStart = time; _crumbs.Clear(); _returning = false; _paused = false; }
            }
            float onScreen = time - _screenStart;

            switch (screen.Screen)
            {
                case DigScreen.Title:
                    if (onScreen > 1.4f && ((int)(onScreen * 4)) % 4 == 0) input.Tap(Keys.Enter);
                    break;
                case DigScreen.Hub:
                    StepHub(world, onScreen, input);
                    break;
                case DigScreen.Summary:
                case DigScreen.Win:
                    if (onScreen > 2.6f && ((int)(onScreen * 4)) % 4 == 0) input.Tap(Keys.Enter);
                    break;
                case DigScreen.Run:
                    StepRun(world, time, deltaTime, time - _runStart, screen, input);
                    break;
            }
        }

        private void StepHub(World world, float onScreen, BotInput input)
        {
            var meta = DigMetaStore.Current;
            // Buy the cheapest affordable upgrades (one every 0.5 s), then start.
            if (onScreen > 1.0f && onScreen < 3.2f && onScreen > 1.0f + _bought * 0.5f)
            {
                int best = -1, bestCost = int.MaxValue;
                for (int i = 0; i < DigUpgrades.All.Count; i++)
                {
                    var u = DigUpgrades.All[i];
                    int cost = DigRunRules.NextCost(meta, u);
                    int have = u.Currency == DigCurrency.Iron ? meta.Iron : meta.Relics;
                    if (cost >= 0 && cost <= have && cost < bestCost) { best = i; bestCost = cost; }
                }
                _bought++;
                if (best >= 0) input.Click(DigMenus.Row(DigScreen.Hub, best).Center.ToVector2());
                return;
            }
            if (onScreen > 3.6f) input.Click(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex).Center.ToVector2());
            else input.MousePosition = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex).Center.ToVector2();
        }

        private void StepRun(World world, float time, float dt, float runTime, DigScreenComponent screen, BotInput input)
        {
            if (!DigWorldUtils.TryGetRun(world, out _, out var run) || run.Ended) return;
            if (run.PerkPending) { if (((int)(time * 4)) % 4 == 0) input.Tap(Keys.D1); return; }

            if (_name == "abandon" && runTime > _scenario.DiveFor)
            {
                if (!screen.Paused) { if (!_paused) { input.Tap(Keys.Escape); _paused = true; } return; }
                input.MousePosition = DigMenus.PauseRow(1).Center.ToVector2();
                if (runTime > _scenario.DiveFor + 1.2f) input.Click(DigMenus.PauseRow(1).Center.ToVector2());
                return;
            }
            if (screen.Paused) return;
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;

            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), world.GetComponent<ColliderComponent>(player));
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);

            if (!_returning && (_crumbs.Count == 0 || Vector2.Distance(_crumbs[^1], pos) > 6f)) _crumbs.Add(pos);
            bool full = dig.Gold >= dig.CarryCap;
            bool homeward = run.Mode != DigMode.Dive && (runTime > _scenario.DiveFor || full || dig.CarryingRelic);
            if (homeward && !_returning) _returning = true;

            Vector2 aim;
            int walk;
            DigToolType tool = DigToolType.Pickaxe;
            bool hold = false;
            if (_returning)
            {
                while (_crumbs.Count > 1 && Vector2.Distance(_crumbs[^1], pos) < 7f) _crumbs.RemoveAt(_crumbs.Count - 1);
                var target = _crumbs.Count > 0 ? _crumbs[^1] : pos;
                // Near the surface: head for the lift and press F.
                Vector2? lift = null;
                foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
                    if (world.GetComponent<DigDepositPointComponent>(e).IsSurface) lift = world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 5);
                if (lift.HasValue && (_crumbs.Count <= 1 || Vector2.Distance(lift.Value, pos) < 24f)) target = lift.Value;
                if (lift.HasValue && Vector2.Distance(lift.Value, pos) < 14f && ((int)(time * 4)) % 2 == 0) input.Tap(Keys.F);
                aim = target - pos;
                walk = Math.Abs(aim.X) > 2f ? Math.Sign(aim.X) : 0;
                if (aim.Y < -5f && time >= _nextJump) { input.Tap(Keys.Space); _nextJump = time + 0.45f; }
            }
            else
            {
                // Ore in sight: go for it; else a staircase down, alternating sides every few seconds.
                var ore = NearestOre(map, pos, 34);
                int side = ((int)(runTime / 5f)) % 2 == 0 ? 1 : -1;
                if (run.Mode == DigMode.Dive) side = ((int)(runTime / 7f)) % 2 == 0 ? 1 : -1;
                aim = ore.HasValue ? ore.Value - pos : new Vector2(side * 0.7f, 0.8f);
                walk = Math.Abs(aim.X) > 3f ? Math.Sign(aim.X) : side;
                // A burst of drill now and then (the feel reads differently), a bomb once in a while.
                if (((int)(runTime / 3f)) % 3 == 2) { tool = DigToolType.Drill; hold = true; }
                if (runTime > 4f && time >= _nextBomb && dig.Bombs > 0 && _name != "abandon") { tool = DigToolType.Bomb; _nextBomb = time + 9f; }
            }

            if (dig.SelectedTool != tool && ((int)(time * 10f)) % 2 == 0) input.Tap(Keys.E);
            if (walk < 0) input.Hold(Keys.A, true);
            if (walk > 0) input.Hold(Keys.D, true);

            float moved = Math.Abs(pos.X - _lastX) + Math.Abs(pos.Y - _lastY);
            _stuck = moved < 0.15f ? _stuck + dt : 0f;
            _lastX = pos.X; _lastY = pos.Y;
            if (_stuck > 0.4f && time >= _nextJump) { input.Tap(Keys.Space); _nextJump = time + 0.5f; _stuck = 0f; }

            if (aim.LengthSquared() < 0.01f) aim = new Vector2(0f, 1f);
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 40f);
            input.LeftButton = hold || ((int)(time * 6f)) % 2 == 0;
        }

        private static Vector2? NearestOre(DigWorldComponent map, Vector2 pos, int radius)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            for (int y = (int)pos.Y - radius; y <= pos.Y + radius; y += 2)
                for (int x = (int)pos.X - radius; x <= pos.X + radius; x += 2)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell != DigCellType.Gold && cell != DigCellType.Crystal && cell != DigCellType.Iron) continue;
                    if (y < pos.Y - 12) continue; // keep heading down
                    float d = Vector2.DistanceSquared(pos, new Vector2(x, y));
                    if (d < bestD) { bestD = d; best = new Vector2(x, y); }
                }
            return best;
        }
    }
}
