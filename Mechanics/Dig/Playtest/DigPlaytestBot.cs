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
    /// summary). Main loop = a shift (DigPlaytestBot.Shift.cs): mines, paths to the lift, goes deeper N times, then
    /// clocks out; at a station it refills and patches up first. Bot <c>feel</c> runs <see cref="DigFeelBot"/> on the feel course (scenario key <c>feel</c>), bot <c>collapse</c> runs <see cref="DigCollapseBot"/> on the cave-in course (key <c>collapse</c>). Not a balance or AI test.
    /// </summary>
    public sealed partial class DigPlaytestBot : IPlaytestBot
    {
        private readonly string _name;
        private readonly DigPlaytestScenario _scenario;
        private DigScreen _lastScreen = (DigScreen)(-1);
        private float _screenStart;
        private float _runStart;
        private readonly List<Vector2> _crumbs = new List<Vector2>();
        private bool _returning;
        private float _lastX, _lastY, _stuck, _nextJump, _nextBomb, _nextGrapple, _digUntil;
        private int _sideFlip = 1;
        private float _bestY, _bestYTime, _ignoreOreUntil, _bestUpY, _bestUpTime, _bombUntil, _grappleUntil;
        private int _bought;
        private bool _paused;
        private DigFeelBot _feel;
        private DigCollapseBot _collapse;
        private float _jumpHoldUntil;

        /// <summary>Jumps are held for 0.3 s (a one-frame tap is a short hop since the variable jump height).</summary>
        private void Jump(float time) => _jumpHoldUntil = time + 0.3f;

        public DigPlaytestBot(string name = "default", DigPlaytestScenario scenario = null)
        {
            _name = name ?? "default";
            _scenario = scenario ?? new DigPlaytestScenario();
            if (_name == "travel") DigHunters.Log = line => Console.WriteLine("[dig-threat] " + line); // footage: the default shift walk, with creature logs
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
                if (screen.Screen == DigScreen.Run) { _runStart = time; _bestY = 0f; _bestYTime = time; _crumbs.Clear(); _returning = false; _paused = false; }
            }
            float onScreen = time - _screenStart;
            if (_name == "front") { StepFront(world, screen, onScreen, input); return; }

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

        private float _cardSince = -1f;
        private float _calmSince = -1f;

        private void StepHub(World world, float onScreen, BotInput input)
        {
            var meta = DigMetaStore.Current;
            // Warden cards: read each for a moment (footage), then confirm.
            if (meta.PendingCards != null && meta.PendingCards.Count > 0)
            {
                if (_cardSince < 0f || onScreen < _cardSince) _cardSince = onScreen;
                input.MousePosition = DigMenus.CardButton.Center.ToVector2();
                if (onScreen - _cardSince > 2.4f) { input.Tap(Keys.Enter); _cardSince = onScreen + 0.6f; }
                _bought = 0;
                _calmSince = -1f;
                return;
            }
            if (_name == "hub") { StepHubTour(world, onScreen, input, meta); return; }
            // Buy the cheapest affordable upgrades (one every 0.5 s), then start.
            if (onScreen > 1.0f && onScreen < 3.2f && onScreen > 1.0f + _bought * 0.5f)
            {
                int best = -1, bestCost = int.MaxValue;
                for (int i = 0; i < DigUpgrades.All.Count; i++)
                {
                    var u = DigUpgrades.All[i];
                    int cost = DigRunRules.NextCost(meta, u);
                    if (!DigLicenses.Has(meta, u.License)) continue;
                    int have = u.Currency == DigCurrency.Iron ? meta.Iron : meta.Relics;
                    if (cost >= 0 && cost <= have && cost < bestCost) { best = i; bestCost = cost; }
                }
                _bought++;
                if (best >= 0) input.Click(DigMenus.Row(DigScreen.Hub, best, DigFrontStyles.For(world, DigScreen.Hub)).Center.ToVector2());
                return;
            }
            if (onScreen > 3.6f) input.Click(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, DigFrontStyles.For(world, DigScreen.Hub)).Center.ToVector2());
            else input.MousePosition = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, DigFrontStyles.For(world, DigScreen.Hub)).Center.ToVector2();
        }

        /// <summary>Bot <c>hub</c> (footage): reads the warden cards, idles on the hub, opens the tunneller, pays iron, steps
        /// the DIVERT share, closes it, then rests on START AT.</summary>
        private void StepHubTour(World world, float onScreen, BotInput input, DigMetaState meta)
        {
            DigScreenComponent screen = default;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); break; }
            if (_calmSince < 0f || onScreen < _calmSince) _calmSince = onScreen;
            float t = onScreen - _calmSince;
            var tunnel = DigMenus.Row(DigScreen.Hub, DigMenus.HubTunnelIndex, DigFrontStyles.For(world, DigScreen.Hub)).Center.ToVector2();
            if (t < 3f) { input.MousePosition = tunnel; return; }
            if (!screen.Tunneller && t < 3.2f) { input.Click(tunnel); return; }
            if (screen.Tunneller)
            {
                var pay = DigMenus.TunnelRow(DigMenus.TunnelPayIron).Center.ToVector2();
                var divert = DigMenus.TunnelRow(DigMenus.TunnelDivert).Center.ToVector2();
                if (t < 5f) input.MousePosition = pay;
                else if (t < 5.2f) input.Click(pay);
                else if (t < 6.5f) input.MousePosition = divert;
                else if (t < 6.7f) input.Click(divert);
                else if (t < 9f) input.MousePosition = divert;
                else if (t < 9.2f) input.Tap(Keys.Escape);
                return;
            }
            input.MousePosition = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartAtIndex, DigFrontStyles.For(world, DigScreen.Hub)).Center.ToVector2();
        }

        private void StepRun(World world, float time, float dt, float runTime, DigScreenComponent screen, BotInput input)
        {
            if (!DigWorldUtils.TryGetRun(world, out _, out var run) || run.Ended) return;
            if (run.Mode == DigMode.Main && DigShiftSystem.TryGetLevel(world, out _, out var shiftLevel)) { StepShift(world, time, dt, shiftLevel, screen, input); return; }
            if (run.PerkPending) { if (((int)(time * 4)) % 4 == 0) input.Tap(Keys.D1); return; }
            if (run.Mode == DigMode.Dive && _name != "abandon" && DigDive.TryGet(world, out _, out var dive)) { StepDive(world, time, dt, dive, screen, input); return; }

            if (_name == "abandon" && runTime > _scenario.DiveFor)
            {
                if (!screen.Paused) { if (!_paused) { input.Tap(Keys.Escape); _paused = true; } return; }
                input.MousePosition = DigMenus.PauseRow(1).Center.ToVector2();
                if (runTime > _scenario.DiveFor + 1.2f) input.Click(DigMenus.PauseRow(1).Center.ToVector2());
                return;
            }
            if (screen.Paused) return;
            if (_name == "feel") { (_feel ??= new DigFeelBot()).Step(world, runTime, dt, input); return; }
            if (_name == "collapse") { (_collapse ??= new DigCollapseBot()).Step(world, runTime, dt, input); return; }
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;

            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), world.GetComponent<ColliderComponent>(player));
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);

            if (!_returning && (_crumbs.Count == 0 || Vector2.Distance(_crumbs[^1], pos) > 6f)) _crumbs.Add(pos);
            bool full = dig.Gold >= dig.CarryCap;
            bool homeward = run.Mode != DigMode.Dive && (runTime > _scenario.DiveFor || full || dig.CarryingRelic
                || (run.Mode == DigMode.Contract && DigContractRules.ReasonToGo(run, dig)));
            if (homeward && !_returning) { _returning = true; _bestUpY = pos.Y; _bestUpTime = time; }

            Vector2 aim;
            int walk;
            DigToolType tool = DigToolType.Pickaxe;
            bool hold = false;
            bool grapple = false;
            if (_returning)
            {
                while (_crumbs.Count > 1 && Vector2.Distance(_crumbs[^1], pos) < 7f) _crumbs.RemoveAt(_crumbs.Count - 1);
                var target = _crumbs.Count > 0 ? _crumbs[^1] : pos;
                // Near the surface: head for the lift and press F.
                Vector2? lift = null;
                foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
                    if (world.GetComponent<DigDepositPointComponent>(e).IsSurface) lift = world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 5);
                if (run.Mode == DigMode.Contract) // CONTRACT: the site lift at the top (the cage banks, F twice leaves)
                    foreach (var e in world.Query<DigLiftComponent, PositionComponent>()) lift = world.GetComponent<PositionComponent>(e).Value + new Vector2(5, 9);
                if (lift.HasValue && (_crumbs.Count <= 1 || Vector2.Distance(lift.Value, pos) < 24f)) target = lift.Value;
                if (lift.HasValue && Vector2.Distance(lift.Value, pos) < 14f && ((int)(time * 4)) % 2 == 0) input.Tap(Keys.F);
                aim = target - pos;
                var toTarget = aim;
                walk = Math.Abs(aim.X) > 2f ? Math.Sign(aim.X) : 0;
                // Pickaxe straight at the next breadcrumb (digs through whatever filled the tunnel); grapple
                // when it is too high to jump to; if neither gets anywhere for a while, dig for a bit.
                if (pos.Y < _bestUpY - 4f) { _bestUpY = pos.Y; _bestUpTime = time; }
                bool nearLift = lift.HasValue && Vector2.Distance(lift.Value, pos) < 14f;
                if ((_stuck > 1.0f || time - _bestUpTime > 2.5f) && time >= _digUntil) { _digUntil = time + 1.6f; _bestUpTime = time + 1.6f; }
                if (time < _digUntil) { /* pickaxe toward the target */ }
                else if (aim.Y < -10f && !nearLift)
                {
                    tool = DigToolType.Grapple;
                    grapple = true;
                    var up = aim; up.Normalize();
                    up += new Vector2(0f, -0.5f); up.Normalize();
                    if (!DigWorldUtils.TryRaycastSolid(map, pos, up, dig.GrappleRange, out _))
                    {
                        // Nothing that way: sweep the upper half-circle for the highest anchor in reach.
                        float bestScore = float.MaxValue;
                        for (int i = 0; i <= 12; i++)
                        {
                            float angle = MathF.PI + MathF.PI * i / 12f;
                            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                            if (!DigWorldUtils.TryRaycastSolid(map, pos, dir, dig.GrappleRange, out var hit) || hit.Y > pos.Y - 8) continue;
                            float score = hit.Y + Math.Abs(hit.X - target.X) * 0.3f;
                            if (score < bestScore) { bestScore = score; up = dir; }
                        }
                    }
                    aim = up;
                }
                if (toTarget.Y < -5f && time >= _nextJump && !dig.GrappleAttached) { Jump(time); _nextJump = time + 0.45f; }
            }
            else
            {
                // A relay close by and gold in the satchel: bank it. Else ore in sight; else a staircase down,
                // alternating sides every few seconds (and turning round when stuck on a wall).
                if (pos.Y > _bestY + 4f) { _bestY = pos.Y; _bestYTime = time; }
                bool onBedrock = DigWorldUtils.GetCell(map, (int)pos.X, (int)pos.Y + 7) == DigCellType.Bedrock;
                if (_stuck > 1.5f || time - _bestYTime > (onBedrock ? 7f : 3f)) // on a bedrock vein: walk on to its end
                {
                    _sideFlip = -_sideFlip; _stuck = 0f; _bestYTime = time;
                    _ignoreOreUntil = time + 4f; // the ore it was chasing is out of reach
                    if (time >= _nextJump) { Jump(time); _nextJump = time + 0.5f; }
                }
                int side = (((int)(runTime / (run.Mode == DigMode.Dive ? 7f : 5f))) % 2 == 0 ? 1 : -1) * _sideFlip;
                Vector2? relay = null;
                if (dig.Gold >= 20 && run.Mode != DigMode.Dive)
                    foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
                    {
                        if (world.GetComponent<DigDepositPointComponent>(e).IsSurface) continue;
                        var at = world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 5);
                        if (Vector2.Distance(at, pos) < 70f) relay = at;
                    }
                var ore = time < _ignoreOreUntil ? null : NearestBar(world, pos, 60f) ?? NearestOre(map, pos, 48);
                if (relay.HasValue)
                {
                    aim = relay.Value - pos;
                    walk = Math.Abs(aim.X) > 2f ? Math.Sign(aim.X) : 0;
                    if (aim.Y < -5f && time >= _nextJump) { Jump(time); _nextJump = time + 0.45f; }
                    if (aim.Length() < 14f && ((int)(time * 4)) % 2 == 0) input.Tap(Keys.F);
                }
                else
                {
                    aim = ore.HasValue ? ore.Value - pos : new Vector2(side * (run.Mode == DigMode.Dive ? 0.35f : 0.7f), 0.8f);
                    walk = Math.Abs(aim.X) > 3f ? Math.Sign(aim.X) : side;
                }
                // A burst of drill now and then (the feel reads differently), a bomb once in a while.
                if (((int)(runTime / 3f)) % 3 == 2) { tool = DigToolType.Drill; hold = true; }
                if (runTime > 4f && time >= _nextBomb && dig.Bombs > 0 && _name != "abandon") { _bombUntil = time + 1.5f; _nextBomb = time + 9f; }
                if (time < _bombUntil) tool = DigToolType.Bomb;
            }

            if (walk < 0) input.Hold(Keys.A, true);
            if (walk > 0) input.Hold(Keys.D, true);

            float moved = Math.Abs(pos.X - _lastX) + Math.Abs(pos.Y - _lastY);
            _stuck = moved < 0.15f ? _stuck + dt : 0f;
            _lastX = pos.X; _lastY = pos.Y;
            if (_stuck > 0.4f && time >= _nextJump && !_returning) { Jump(time); _nextJump = time + 0.5f; _stuck = 0f; }

            if (time < _jumpHoldUntil) input.Hold(Keys.Space, true);
            if (aim.LengthSquared() < 0.01f) aim = new Vector2(0f, 1f);
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 40f);
            if (grapple)
            {
                // Press to fire, keep holding while the line pulls (a miss lets go and tries again in 0.5 s).
                bool fire = !dig.GrappleAttached && time >= _nextGrapple;
                if (fire) _nextGrapple = time + 0.5f;
                DigBotTools.Hold(input, DigToolType.Grapple, fire || dig.GrappleAttached);
            }
            else if (tool == DigToolType.Bomb)
            {
                // One throw, then back to digging.
                DigBotTools.Hold(input, DigToolType.Bomb, true);
                _bombUntil = 0f;
            }
            else DigBotTools.Hold(input, tool, hold || ((int)(time * 6f)) % 2 == 0);
        }

        private static bool ClearLine(DigWorldComponent map, Vector2 from, Vector2 to)
        {
            float length = Vector2.Distance(from, to);
            for (float d = 6f; d < length; d += 2f)
            {
                var p = Vector2.Lerp(from, to, d / length);
                if (DigWorldUtils.GetCell(map, (int)p.X, (int)p.Y) != DigCellType.Empty) return false;
            }
            return true;
        }

        /// <summary>Gold / iron bars (hit them with the pick) close by and not above the bot.</summary>
        private static Vector2? NearestBar(World world, Vector2 pos, float radius)
        {
            Vector2? best = null;
            float bestD = radius * radius;
            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                var c = new Vector2(b.Center.X, b.Center.Y);
                if (c.Y < pos.Y - 12) continue;
                float d = Vector2.DistanceSquared(c, pos);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        private static Vector2? NearestOre(DigWorldComponent map, Vector2 pos, int radius)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            for (int y = (int)pos.Y - radius; y <= pos.Y + radius; y += 2)
                for (int x = (int)pos.X - radius; x <= pos.X + radius; x += 2)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (!DigOres.IsValuable(cell)) continue;
                    if (y < pos.Y - 12) continue; // keep heading down
                    float d = Vector2.DistanceSquared(pos, new Vector2(x, y));
                    if (d < bestD) { bestD = d; best = new Vector2(x, y); }
                }
            return best;
        }
    }
}
