using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.PipMote.Playtest
{
    /// <summary>
    /// Footage bot for PIP &amp; MOTE (tools\playtest.cmd name 40 default platform --scenario level:1-1). Menus and the
    /// world map with keyboard keys (map: breadth-first walk to the first open level not cleared); normal levels with
    /// <see cref="PipRouteDriver"/> (replays the level solver's moves: dives, slides, pounds, catches, throws); the boss
    /// with keys (Mote at wind-ups and leaps, jump charges and ridges, pound him while dazed). Scenario keys
    /// <c>exit:secret</c>, <c>stones:off|N</c>. Footage and smoke only, not balance.
    /// </summary>
    public sealed class PipPlaytestBot : IPlaytestBot
    {
        private readonly string _name;
        private readonly PipScenario _scenario;
        private readonly BotKeyPresses _enter = new BotKeyPresses(Keys.Enter);
        private readonly BotKeyPresses _jump = new BotKeyPresses(Keys.Space);
        private readonly BotKeyPresses _throw = new BotKeyPresses(Keys.X);
        private readonly BotKeyPresses _down = new BotKeyPresses(Keys.Down);
        private readonly BotKeyPresses _up = new BotKeyPresses(Keys.Up);
        private float _nextMenuTap;
        private int _shopSteps;
        private float _mapEnterAt = -1f;
        private PipRouteDriver _route;

        public PipPlaytestBot(string name, PipScenario scenario)
        {
            _name = name ?? "default";
            _scenario = scenario ?? new PipScenario();
        }

        /// <summary>Bot "menus": title SETTINGS (walk every row), back, then the map's pause menu.</summary>
        private readonly MenuTourScript _menuTour = MenuTourScript.Parse("2:Up 2.4:Up 2.8:Enter 3.8:Down*4@0.9 8.5:Escape 10:Enter 13:Escape 14:Down*3@0.9");

        public void Step(World world, float time, float dt, BotInput input)
        {
            PipContext ctx = null;
            foreach (var e in world.Query<PipContextComponent>()) { ctx = world.GetComponent<PipContextComponent>(e).Context; break; }
            input.ReleaseAll();
            if (_name == "menus") { _menuTour.Step(time, input); return; } // settings + pause for screenshots
            if (ctx == null) { Apply(time, input); return; }

            if (ctx.Screen == PipScreen.Ending && !ctx.DialogueOpen && ctx.ScreenTime < 8f) { Apply(time, input); return; }
            if (ctx.DialogueOpen || ctx.Overlay == PipOverlay.Results || ctx.Screen == PipScreen.Ending ||
                (ctx.Screen == PipScreen.Level && ctx.Level != null && ctx.Level.Phase == PipLevelPhase.Intro))
            {
                TapMenu(time, ctx.Overlay == PipOverlay.Results ? 1.6f : 0.9f);
                Apply(time, input);
                return;
            }

            if (ctx.Overlay == PipOverlay.Shop)
            {
                // Browse and buy: down, confirm, down, confirm...
                if (time >= _nextMenuTap)
                {
                    _nextMenuTap = time + 0.7f;
                    if (_shopSteps++ % 2 == 0) _enter.Press(time, 0.08f); else _down.Press(time, 0.08f);
                }
                Apply(time, input);
                return;
            }

            switch (ctx.Screen)
            {
                case PipScreen.Title:
                    if (ctx.ScreenTime > 3f) TapMenu(time, 1.2f);
                    break;
                case PipScreen.Map:
                    StepMap(world, ctx, time, input);
                    break;
                case PipScreen.Level:
                    StepLevel(world, ctx, time, dt, input);
                    break;
            }
            Apply(time, input);
        }

        private void TapMenu(float time, float every)
        {
            if (time < _nextMenuTap) return;
            _nextMenuTap = time + every;
            _enter.Press(time, 0.08f);
        }

        private void Apply(float time, BotInput input)
        {
            _enter.Apply(time, input);
            _jump.Apply(time, input);
            _throw.Apply(time, input);
            _down.Apply(time, input);
            _up.Apply(time, input);
        }

        private void StepMap(World world, PipContext ctx, float time, BotInput input)
        {
            if (_mapEnterAt < 0f) _mapEnterAt = time + 1.5f;
            if (time < _mapEnterAt) return;
            var field = PipOverworld.Field;
            bool Open(string key) => PipMapData.Meets(key, ctx.Save, ctx.Scenario.AllOpen);
            var map = ctx.Map;
            if (map == null) return;
            var here = field.CellOf(map.Walker.Position);
            var reach = field.Reachable(here, Open);
            // Target: the first reachable level not cleared yet (in chapter order), else 1-1.
            string target = null;
            foreach (var def in PipLevels.All)
                if (!ctx.Save.IsCleared(def.Id) && field.IndexOf(def.Id) >= 0 && reach.Contains(field.Spots[field.IndexOf(def.Id)].Cell)) { target = def.Id; break; }
            if (!string.IsNullOrEmpty(_scenario.MapTarget)) target = _scenario.MapTarget;
            target ??= "1-1";
            int ti = field.IndexOf(target);
            if (ti < 0) return;
            if (map.Spot == ti) { if (!_jump.Busy(time)) _jump.Press(time + 0.034f, 0.08f); return; }
            var path = PipOverworld.PathTo(here, field.Spots[ti].Cell, Open);
            if (path == null || path.Count == 0) return;
            // Walk cell to cell along the path: move on one axis at a time, lining up with the cell centre first
            // (holding two arrows at a corner used to wedge Pip against the wood).
            var next = path[Math.Min(path.Count - 1, 1)];
            var center = field.CenterOf(here);
            var pos = map.Walker.Position;
            int sx = Math.Sign(next.X - here.X), sy = Math.Sign(next.Y - here.Y);
            if (sx != 0)
            {
                if (Math.Abs(pos.Y - center.Y) > 2f) input.Hold(pos.Y < center.Y ? Keys.Down : Keys.Up, true);
                else input.Hold(sx > 0 ? Keys.Right : Keys.Left, true);
            }
            else if (sy != 0)
            {
                if (Math.Abs(pos.X - center.X) > 2f) input.Hold(pos.X < center.X ? Keys.Right : Keys.Left, true);
                else input.Hold(sy > 0 ? Keys.Down : Keys.Up, true);
            }
            else
            {
                var d = field.CenterOf(next) - pos;
                if (Math.Abs(d.X) > 1f) input.Hold(d.X > 0 ? Keys.Right : Keys.Left, true);
                if (Math.Abs(d.Y) > 1f) input.Hold(d.Y > 0 ? Keys.Down : Keys.Up, true);
            }
        }

        private void StepLevel(World world, PipContext ctx, float time, float dt, BotInput input)
        {
            var level = ctx.Level;
            if (level == null || level.Phase != PipLevelPhase.Playing) { ctx.Drive = null; return; }
            if (!PipWorld.TryHero(world, out var hero, out var body)) return;
            if (PipBoss.TryBoss(world, out var bossEntity, out var boss))
            {
                ctx.Drive = null;
                if (boss.Started && boss.State != PipBossState.Defeated) FightBoss(world, ctx, bossEntity, boss, body, time, input);
                else if (!boss.Started && body.Center.X < world.GetComponent<SideScrollerBodyComponent>(bossEntity).Center.X - 150) input.Hold(Keys.Right, true);
                return;
            }
            if (level.Def.Boss) { ctx.Drive = null; return; }
            // Normal levels: the solver-route driver plays through PipContext.Drive.
            if (_route == null || _route.Context != ctx) _route = new PipRouteDriver(ctx, _scenario); // a new level = a new world and context
            if (!_route.Ready(level.Def)) _route.Prepare(level.Def);
            ctx.Drive = _route.Drive;
        }

        // Boss: Mote at the wind-up or mid-leap, jump the charge and the ridges, pound under a loose stone in the last phase,
        // pound (or stomp) him while he is dazed.
        private void FightBoss(World world, PipContext ctx, Entity bossEntity, PipBossComponent boss, SideScrollerBodyComponent body, float time, BotInput input)
        {
            var bb = world.GetComponent<SideScrollerBodyComponent>(bossEntity);
            float dx = bb.Center.X - body.Center.X;
            int toward = Math.Sign(dx);
            int move = 0;
            switch (boss.State)
            {
                case PipBossState.WindUp:
                    if (body.Facing != toward) move = toward;
                    else if (!_throw.Busy(time)) _throw.Press(time + 0.034f, 0.08f);
                    break;
                case PipBossState.Dazed:
                case PipBossState.Land:
                    move = Math.Abs(dx) > 6f ? toward : 0;
                    if (Math.Abs(dx) < 46f && body.Grounded && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.4f);
                    // over him on the way down: pound
                    if (!body.Grounded && body.Velocity.Y > -60f && Math.Abs(dx) < 14f && body.Bottom < bb.Pixel.Y && !_down.Busy(time)) _down.Press(time, 0.05f);
                    break;
                case PipBossState.Charge:
                    move = -toward;
                    if (Math.Abs(dx) < 70f && Math.Sign(bb.Velocity.X) == -toward && body.Grounded && !_jump.Busy(time)) { _jump.Press(time + 0.034f, 0.35f); move = toward; }
                    break;
                case PipBossState.Leap:
                    if (!bb.Grounded && !boss.Flipped && !_throw.Busy(time)) { if (body.Facing != toward) move = toward; else _throw.Press(time + 0.034f, 0.08f); }
                    else move = Math.Abs(dx) < 80f ? -toward : 0;
                    break;
                default:
                    move = Math.Abs(dx) < 90f ? -toward : 0;
                    break;
            }
            foreach (var w in world.Query<PipShockwaveComponent>())
            {
                var wave = world.GetComponent<PipShockwaveComponent>(w);
                float wdx = (body.Center.X - wave.Position.X) * wave.Direction;
                if (wdx > 0f && wdx < 34f && body.Grounded && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.3f);
            }
            if (body.Pixel.X < boss.ArenaLeft + 20 && move < 0) move = 0;
            if (body.Pixel.X > boss.ArenaRight - 32 && move > 0) move = 0;
            if (move > 0) input.Hold(Keys.Right, true);
            else if (move < 0) input.Hold(Keys.Left, true);
        }
    }
}
