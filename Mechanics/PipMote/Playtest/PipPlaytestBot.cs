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
    /// Footage bot for PIP &amp; MOTE (tools\playtest.cmd name 40 default platform --scenario level:1-1). Plays through
    /// menus and levels with keyboard keys: runs right, follows the invisible bot hints in the level text (jump, short
    /// hop, throw, throw up, wait for a platform, drop through, change direction), stomps enemies in its way, wall jumps
    /// up shafts and rides moving platforms. Footage and smoke only, not balance.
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
        private int _dir = 1;
        private float _pauseMove;
        private bool _waiting;
        private Point _lastHintTile = new Point(-99, -99);
        private PipLevelDef _hintLevel;
        private Dictionary<Point, PipSpawn> _hints = new Dictionary<Point, PipSpawn>();
        private float _stuckTime;
        private int _stuckX = int.MinValue, _stuckTries;
        private int _seekSwitch = -1;
        private bool _seekThrowOnly;
        private float _lastX;
        private float _nextMenuTap;
        private int _shopSteps;
        private float _mapEnterAt = -1f;

        public PipPlaytestBot(string name, PipScenario scenario)
        {
            _name = name ?? "default";
            _scenario = scenario ?? new PipScenario();
        }

        public void Step(World world, float time, float dt, BotInput input)
        {
            PipContext ctx = null;
            foreach (var e in world.Query<PipContextComponent>()) { ctx = world.GetComponent<PipContextComponent>(e).Context; break; }
            input.ReleaseAll();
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
            // Walk toward the first uncleared level, then enter it.
            string target = null;
            foreach (var def in PipLevels.All) if (!ctx.Save.IsCleared(def.Id)) { target = def.Id; break; }
            target ??= "1-1";
            var graph = PipMapData.Build();
            int ti = graph.IndexOf(target);
            string here = string.IsNullOrEmpty(ctx.Save.MapNode) ? PipMapData.Home : ctx.Save.MapNode;
            int hi = graph.IndexOf(here);
            if (hi == ti) { if (!_jump.Busy(time)) _jump.Press(time + 0.034f, 0.08f); return; }
            var d = graph.Nodes[ti].Position - graph.Nodes[hi].Position;
            // Step along the path one neighbour at a time (the map is a chain).
            foreach (int n in graph.Neighbours(hi))
            {
                if (graph.IndexOf(PipMapData.Shop) == n) continue;
                var nd = graph.Nodes[n].Position - graph.Nodes[hi].Position;
                if (Vector2.Dot(nd, d) <= 0f) continue;
                if (nd.X > 20) input.Hold(Keys.Right, true);
                else if (nd.X < -20) input.Hold(Keys.Left, true);
                if (nd.Y < -20) _up.Press(time, 0.05f);
                else if (nd.Y > 20) _down.Press(time, 0.05f);
                break;
            }
        }

        private void StepLevel(World world, PipContext ctx, float time, float dt, BotInput input)
        {
            var level = ctx.Level;
            if (level == null || level.Phase != PipLevelPhase.Playing) return;
            if (_hintLevel != level.Def)
            {
                _hintLevel = level.Def;
                _hints = new Dictionary<Point, PipSpawn>();
                foreach (var s in level.Layout.Spawns)
                    if (s.Kind >= PipSpawn.BotRight) _hints[s.Tile] = s.Kind;
                _dir = 1;
            }
            if (!PipWorld.TryHero(world, out var hero, out var body)) return;
            var h = world.GetComponent<PipHeroComponent>(hero);
            if (h.Dead) { _waiting = false; if (_hintLevel.Theme != PipTheme.Hollow) _dir = 1; return; }

            var tile = new Point((int)(body.Center.X / 16), (int)(body.Center.Y / 16));
            bool gustWait = body.Grounded && GustAgainst(world, body, _dir) && GapAhead(level.Map, body, _dir);
            if (gustWait) { _lastHintTile = new Point(-99, -99); input.Hold(Keys.Left, false); return; }
            if (tile != _lastHintTile && _hints.TryGetValue(tile, out var hint))
            {
                _lastHintTile = tile;
                Hint(hint, body, time);
            }
            else if (!_hints.ContainsKey(tile)) _lastHintTile = new Point(-99, -99);

            _pauseMove = Math.Max(0f, _pauseMove - dt);
            if (PipBoss.TryBoss(world, out var bossEntity, out var boss) && boss.Started && boss.State != PipBossState.Defeated)
            {
                FightBoss(world, bossEntity, boss, body, time, input);
                return;
            }
            int move = _pauseMove > 0f ? 0 : _dir;
            var map = level.Map;

            if (_waiting && OnMover(world, body)) _waiting = false;
            if (_waiting)
            {
                // Walk to the ledge, then wait there for the platform.
                int lead = _dir > 0 ? body.Pixel.X + body.Box.Width + 2 : body.Pixel.X - 3;
                bool floorAhead = map.Get(lead / 16, (body.Bottom + 1) / 16) != SideScroller.Data.TileCollision.Empty;
                move = floorAhead && body.Grounded ? _dir : 0;
                if (TryBoardMover(world, body, out bool jumpNeeded, out bool walk))
                {
                    _waiting = false;
                    if (jumpNeeded && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.3f);
                    move = _dir;
                }
            }
            else if (OnMover(world, body, out var deck))
            {
                // Walk to the front of the platform, then hop off once solid ground is close.
                int lead = _dir > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X;
                bool roomOnDeck = _dir > 0 ? lead + 3 < deck.Right : lead - 3 > deck.Left;
                move = roomOnDeck ? _dir : 0;
                for (int dx = 2; dx <= 28; dx += 2)
                {
                    int x = _dir > 0 ? lead + dx : lead - dx;
                    if (GroundBelow(map, x, body.Bottom))
                    {
                        move = _dir;
                        if (dx > 6 && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.18f);
                        break;
                    }
                }
            }

            // Walk under a switch, then jump into it (or throw Mote up when it is too high).
            if (_seekSwitch >= 0 && body.Grounded)
            {
                float target = _seekSwitch * 16 + 8;
                float off = target - body.Center.X;
                if (Math.Abs(off) > 3f) move = Math.Sign(off);
                else
                {
                    var sw = FindSwitchRow(level, _seekSwitch, body);
                    if (!_seekThrowOnly && body.Pixel.Y - (sw + 1) * 16 <= 40) _jump.Press(time + 0.034f, 0.32f);
                    else { _up.Press(time, 0.3f); _throw.Press(time + 0.05f, 0.15f); }
                    _seekSwitch = -1;
                    _seekThrowOnly = false;
                    _pauseMove = 0.6f;
                    move = 0;
                }
            }

            // Wall jumps up shafts.
            if (_hintLevel.Theme == PipTheme.Hollow && !body.Grounded && body.WallSide != 0 && body.Velocity.Y > -40f)
            {
                _dir = -body.WallSide;
                if (!_jump.Busy(time)) _jump.Press(time + 0.034f, 0.3f);
                move = body.WallSide; // keep pressing into the wall until the kick
            }
            else if (!body.Grounded && body.WallJumpLock <= 0f && _hintLevel.Theme == PipTheme.Hollow) move = _dir;

            // Stomp enemies in the way.
            if (body.Grounded && !_waiting && EnemyAhead(world, body, move != 0 ? move : _dir) && !_jump.Busy(time)) { _jump.Press(time + 0.034f, 0.2f); _pauseMove = 0.3f; }

            // Unstick
            if (move != 0 && (body.Grounded || body.WallSide == 0) && Math.Abs(body.Pixel.X - _lastX) < 0.5f) _stuckTime += dt; else _stuckTime = 0f;
            _lastX = body.Pixel.X;
            if (_stuckTime > 0.6f && !_jump.Busy(time))
            {
                // Cracked rock in the way: throw Mote at it. Otherwise jump, and after a few tries turn around.
                if (CrackedAhead(level, body, _dir)) { _throw.Press(time + 0.034f, 0.1f); _pauseMove = 0.4f; }
                else if (ColorWallAhead(level, body, _dir) && FindSwitch(level, body, out int switchCol)) _seekSwitch = switchCol;
                else if (Math.Abs(body.Pixel.X - _stuckX) < 4 && ++_stuckTries >= 3) { _dir = -_dir; _stuckTries = 0; }
                else _jump.Press(time + 0.034f, 0.32f);
                if (Math.Abs(body.Pixel.X - _stuckX) >= 4) { _stuckX = body.Pixel.X; _stuckTries = 0; }
                _stuckTime = 0f;
            }

            if (move > 0) input.Hold(Keys.Right, true);
            else if (move < 0) input.Hold(Keys.Left, true);
        }

        private void Hint(PipSpawn hint, SideScrollerBodyComponent body, float time)
        {
            switch (hint)
            {
                case PipSpawn.BotRight: _dir = 1; break;
                case PipSpawn.BotLeft: _dir = -1; break;
                case PipSpawn.BotJump: if (!_jump.Busy(time)) _jump.Press(time + 0.034f, 0.32f); break;
                case PipSpawn.BotShort: if (!_jump.Busy(time)) _jump.Press(time + 0.034f, 0.07f); break;
                case PipSpawn.BotThrow: _throw.Press(time + 0.034f, 0.12f); _pauseMove = 0.35f; break;
                case PipSpawn.BotThrowUp: _seekSwitch = (int)(body.Center.X / 16); _seekThrowOnly = true; break;
                case PipSpawn.BotWait: _waiting = true; break;
                case PipSpawn.BotDrop: _down.Press(time, 0.25f); _jump.Press(time + 0.05f, 0.08f); break;
            }
        }

        private static bool GroundBelow(SideScroller.Data.TileCollisionMap map, int x, int feetY)
        {
            for (int row = (feetY - 2) / 16; row <= (feetY + 40) / 16; row++)
                if (map.Get(x / 16, row) != SideScroller.Data.TileCollision.Empty) return true;
            return false;
        }

        private static bool OnMover(World world, SideScrollerBodyComponent body) => OnMover(world, body, out _);

        private static bool OnMover(World world, SideScrollerBodyComponent body, out Rectangle deck)
        {
            deck = Rectangle.Empty;
            if (!body.Grounded) return false;
            foreach (var e in world.Query<MovingSolidComponent>())
            {
                var r = world.GetComponent<MovingSolidComponent>(e).Bounds;
                if (Math.Abs(body.Bottom - r.Top) <= 1 && body.Pixel.X + body.Box.Width > r.Left && body.Pixel.X < r.Right) { deck = r; return true; }
            }
            return false;
        }

        private bool TryBoardMover(World world, SideScrollerBodyComponent body, out bool jump, out bool walk)
        {
            jump = false; walk = false;
            if (!body.Grounded) return false;
            foreach (var e in world.Query<MovingSolidComponent>())
            {
                var m = world.GetComponent<MovingSolidComponent>(e);
                var r = m.Bounds;
                int lead = _dir > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X;
                int near = _dir > 0 ? r.Left - lead : lead - r.Right;
                int rise = body.Bottom - r.Top;
                if (Math.Abs(rise) <= 2 && near >= -6 && near <= 4) { walk = true; return true; }
                if (rise > 4 && rise <= 40 && near >= 0 && near <= 24 && m.LastDelta.X * _dir <= 0) { jump = true; return true; }
            }
            return false;
        }

        // Boss: throw Mote during the wind-up, hop over charges and shockwaves, stomp while dazed.
        private void FightBoss(World world, Entity bossEntity, PipBossComponent boss, SideScrollerBodyComponent body, float time, BotInput input)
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
                    if (Math.Abs(dx) < 40f && body.Grounded && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.3f);
                    break;
                case PipBossState.Charge:
                    move = -toward;
                    if (Math.Abs(dx) < 70f && Math.Sign(bb.Velocity.X) == -toward && body.Grounded && !_jump.Busy(time)) { _jump.Press(time + 0.034f, 0.32f); move = toward; }
                    break;
                default:
                    // Keep some distance and dodge shockwaves.
                    move = Math.Abs(dx) < 90f ? -toward : 0;
                    foreach (var w in world.Query<PipShockwaveComponent>())
                    {
                        var wave = world.GetComponent<PipShockwaveComponent>(w);
                        if (Math.Abs(wave.Position.X - body.Center.X) < 40f && body.Grounded && !_jump.Busy(time)) _jump.Press(time + 0.034f, 0.25f);
                    }
                    break;
            }
            if (body.Pixel.X < boss.ArenaLeft + 20 && move < 0) move = 0;
            if (body.Pixel.X > boss.ArenaRight - 32 && move > 0) move = 0;
            if (move > 0) input.Hold(Keys.Right, true);
            else if (move < 0) input.Hold(Keys.Left, true);
        }

        private static bool ColorWallAhead(PipLevelState level, SideScrollerBodyComponent body, int dir)
        {
            int x = dir > 0 ? body.Pixel.X + body.Box.Width + 4 : body.Pixel.X - 5;
            for (int y = body.Pixel.Y; y < body.Bottom; y += 4)
            {
                var t = level.Layout.At(x / 16, y / 16);
                if (t == PipTile.Red || t == PipTile.Blue) return true;
            }
            return false;
        }

        private static bool FindSwitch(PipLevelState level, SideScrollerBodyComponent body, out int col)
        {
            int hx = (int)body.Center.X / 16, hy = body.Bottom / 16;
            col = -1;
            for (int d = 0; d <= 10 && col < 0; d++)
                foreach (int x in new[] { hx - d, hx + d })
                    for (int y = hy - 7; y < hy; y++)
                        if (level.Layout.At(x, y) == PipTile.Switch) { col = x; break; }
            return col >= 0;
        }

        private static int FindSwitchRow(PipLevelState level, int col, SideScrollerBodyComponent body)
        {
            int hy = body.Bottom / 16;
            for (int y = hy - 1; y >= hy - 7; y--) if (level.Layout.At(col, y) == PipTile.Switch) return y;
            return hy - 4;
        }

        private static bool GustAgainst(World world, SideScrollerBodyComponent body, int dir)
        {
            foreach (var e in world.Query<ForceZoneComponent>())
            {
                var z = world.GetComponent<ForceZoneComponent>(e);
                if ((z.IsOn || z.IsWarning) && z.Area.Contains(body.Center.ToPoint()) && Math.Sign(z.Acceleration.X) == -dir) return true;
            }
            return false;
        }

        private static bool GapAhead(SideScroller.Data.TileCollisionMap map, SideScrollerBodyComponent body, int dir)
        {
            int lead = dir > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X;
            for (int dx = 4; dx <= 40; dx += 6)
            {
                int x = lead + dx * dir;
                if (map.Get(x / 16, (body.Bottom + 1) / 16) == SideScroller.Data.TileCollision.Empty) return true;
            }
            return false;
        }

        private static bool CrackedAhead(PipLevelState level, SideScrollerBodyComponent body, int dir)
        {
            int x = dir > 0 ? body.Pixel.X + body.Box.Width + 4 : body.Pixel.X - 5;
            for (int y = body.Pixel.Y; y < body.Bottom; y += 4)
                if (level.Layout.At(x / 16, y / 16) == PipTile.Cracked) return true;
            return false;
        }

        private static bool EnemyAhead(World world, SideScrollerBodyComponent body, int dir)
        {
            foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>())
            {
                var en = world.GetComponent<PipEnemyComponent>(e);
                if (en.Kind == PipEnemyKind.Boss) continue;
                var b = world.GetComponent<SideScrollerBodyComponent>(e);
                float dx = (b.Center.X - body.Center.X) * dir;
                if (dx > 4f && dx < 30f && Math.Abs(b.Center.Y - body.Center.Y) < 20f) return true;
            }
            return false;
        }
    }
}
