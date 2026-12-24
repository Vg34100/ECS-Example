using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.TopDown.Playtest
{
    /// <summary>
    /// THORNVALE footage bot. Follows the scenario's plan, one step at a time (steps joined by '+', args by '@'):
    ///   fight            beat everything in the room (dodges tells, flanks shields, seeds wisps)
    ///   boss             the boss fight (beetle: hit it while stunned, seed it; moth: hook it down, then the sword)
    ///   go@X@Y           walk to a local tile of the current room      exit@N|S|E|W   walk off that edge (scrolls)
    ///   face@N|S|E|W|NE|NW|SE|SW    swing  seed  dash  hook  talk (interact)  cut (cut grass nearby for 3 s)
    ///   stairs           walk onto the room's stairs                    wait@S   idle S seconds
    ///   confirm          press the menu / dialogue button               loot     pick up drops in the room
    /// Dialogue is always paged through. Without a plan it plays a short tour of the vale.
    /// Footage only: no balance conclusions.
    /// </summary>
    public sealed class TdPlaytestBot : IPlaytestBot
    {
        private readonly string _name;
        private readonly TdScenario _scenario;
        private readonly List<string> _plan;
        private int _step;
        private float _stepTime;
        private float _lastPress;
        private Vector2 _strafe = Vector2.UnitX;
        private float _strafeTimer;
        private float _stuckTimer;
        private Vector2 _lastPos;

        /// <summary>Default plan: a walk through the open vale (start -> village -> elder -> east road -> the cliffs' ledge).</summary>
        public static readonly string[] Tour =
        {
            "wait@0.8", "cut", "to@52@43", "to@47@34", "face@N", "talk", "wait@0.4", "to@69@32", "to@80@31", "face@N", "talk",
            "to@100@28", "fight@6", "to@114@22", "to@102@15", "to@102@20", "to@90@32", "wait@1",
        };

        /// <summary>Gimmick lab tours (used when the scenario has gimmick:name and no plan).</summary>
        public static readonly string[] SwapPlan =
        {
            "wait@0.6", "to@2@3", "face@N", "talk", "wait@0.3", "to@9@5", "face@E", "gim@0.9", "exit@E",
            "to@26@5", "face@E", "gim@1.0", "to@36@7", "exit@S",
            "zap@16", "fight@6", "exit@W",
            "to@16@14", "face@W", "gim@0.9", "face@W", "gim@0.9", "zap@6", "wait@1",
        };

        public static readonly string[] HeftPlan =
        {
            "wait@0.6", "to@2@3", "face@N", "talk", "wait@0.3", "to@9@5", "gim@0.5", "hold@E@3.4", "gim@0.4", "exit@E",
            "to@26@2", "hold@S@0.8", "gim@0.4", "hold@S@5@36@7", "gim@0.4", "to@36@8", "exit@S",
            "to@34@14", "gim@0.4", "hold@W@1.6", "wait@1.2", "gim@0.4", "to@34@14", "hold@W@3.5",
            "to@9@12@12", "gim@0.4", "fight@12", "wait@1",
        };

        public static readonly string[] BindPlan =
        {
            "wait@0.6", "to@2@3", "face@N", "talk", "wait@0.3", "to@6@4", "face@E", "gim@0.4", "face@E", "gim@0.9", "to@14@5", "exit@E",
            "to@25@5", "face@E", "gim@0.4", "face@W", "gim@1.2", "to@34@1", "face@S", "gim@0.4", "face@S", "gim@1.2", "to@36@7", "exit@S",
            "zap@16", "fight@6", "exit@W",
            "to@17@14", "face@W", "gim@0.4", "face@W", "gim@1.2", "to@11@15", "face@W", "gim@0.4", "face@W", "gim@1.2", "wait@1",
        };

        /// <summary>World-scale power lab tours (round 3; gimmick:twovales|shrink|imprint and no plan). Global tiles.</summary>
        public static readonly string[] ValesPlan =
        {
            "wait@0.6", "to@3@2", "pow@0.9", "to@10@3", "to@13@2", "pow@0.9", "to@18@4", "exit@E",
            "to@23@2", "wait@0.6", "pow@1.2", "wait@0.8", "to@36@8", "exit@S",
            "to@25@16", "pow@1.0", "to@25@13", "to@23@13", "face@N", "talk", "wait@0.4", "to@25@16", "pow@0.8", "to@21@17", "exit@W",
            "to@12@17", "hold@W@2.4", "to@2@13", "face@N", "talk", "wait@0.4", "to@3@16", "pow@0.8", "gim@0.4", "to@7@17", "hold@E@3.0", "wait@1",
        };

        public static readonly string[] ShrinkPlan =
        {
            "wait@0.6", "to@6@5", "pow@0.8", "to@13@5", "pow@0.8", "exit@E",
            "to@21@4", "pow@0.8", "to@26@2", "to@33@2", "to@34@7", "to@36@8", "exit@S",
            "to@26@12@8", "face@S", "pow@0.05", "swing", "wait@0.25", "swing", "wait@0.25", "swing", "fight@10", "exit@W",
            "to@12@16", "pow@0.8", "to@6@16", "face@W", "seed", "to@12@16", "wait@1.6", "to@3@14", "pow@0.6", "to@2@13", "face@N", "talk", "wait@1",
        };

        public static readonly string[] ImprintPlan =
        {
            "wait@0.5", "take@HOP", "to@8@4", "face@E", "pow@1.0", "wait@0.3", "exit@E",
            "wait@0.4", "take@SPARK", "to@25@4", "face@N", "pow@0.8", "to@34@4", "face@N", "pow@1.0", "to@36@7", "exit@S",
            "take@SHELL", "to@27@14", "face@E", "pow@0.4", "hold@E@1.2", "fight@16", "exit@W",
            "wait@0.5", "take@HOP", "to@13@14", "face@W", "pow@1.0", "wait@0.4", "to@7@14", "gim@0.4", "face@W", "pow@1.2", "wait@1",
        };

        public TdPlaytestBot(string name, TdScenario scenario)
        {
            _name = name ?? "default";
            _scenario = scenario ?? new TdScenario();
            TdLog.Enabled = true;
            _plan = _scenario.Plan.Count > 0 ? _scenario.Plan : new List<string>(_scenario.Gimmick switch
            {
                Gimmicks.TdGimmick.Swap => SwapPlan,
                Gimmicks.TdGimmick.Heft => HeftPlan,
                Gimmicks.TdGimmick.Bind => BindPlan,
                _ when _scenario.Pitch != Pitches.TdPitch.None => PitchPlan(_scenario.Pitch, _scenario.Stage),
                _ => _scenario.Power switch
                {
                    Powers.TdPower.TwoVales => ValesPlan,
                    Powers.TdPower.Shrink => ShrinkPlan,
                    Powers.TdPower.Imprint => ImprintPlan,
                    _ => Tour,
                },
            });
        }

        private float _clock;
        private int _readPage = -1;
        private TdDialogue _readDialogue;
        private float _pageDoneAt = -1f, _lineupTime;
        private int _lineupPresses;
        /// <summary>Bot "menus": title SETTINGS (walk every row), back, NEW GAME, then the pause menu.</summary>
        private readonly MenuTourScript _menuTour = MenuTourScript.Parse("2:Up 2.4:Up 2.8:Enter 3.8:Down*5@0.9 9:Escape 10.6:Enter 15:Escape 16:Down*3@0.9");

        public string CurrentStep => _step < _plan.Count ? _plan[_step] : "done";

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            _clock = time;
            var session = TdQuery.Session(world);
            if (session == null) return;
            if (_name == "menus") { _menuTour.Step(time, input); return; } // settings + pause for screenshots
            var player = TdQuery.Player(world);

            if (session.Screen == TdScreen.Title)
            {
                if (time > 2.5f && time - _lastPress > 1f) { input.Tap(Keys.Enter); _lastPress = time; }
                return;
            }
            if (session.Screen == TdScreen.Ending) { return; }
            if (session.Screen == TdScreen.Dead)
            {
                if (time - _lastPress > 1.5f) { input.Tap(Keys.Enter); _lastPress = time; }
                return;
            }
            if (session.Screen != TdScreen.Play || player == null) return;
            if (session.Dialogue != null)
            {
                // The press that opened it is spent: never hold the key again after the dialogue closes (re-opens it).
                if (_stepTime < 0.12f) _stepTime = 0.12f;
                // Round 4: let each page type out, leave it up long enough to read (footage), then page on.
                var typer = session.Dialogue.Typer;
                if (session.Dialogue.Page != _readPage || session.Dialogue != _readDialogue) { _readPage = session.Dialogue.Page; _readDialogue = session.Dialogue; _pageDoneAt = -1f; }
                if (!typer.Done) { _pageDoneAt = -1f; if (time - _lastPress > 6f) { input.Tap(Keys.E); _lastPress = time; } return; }
                if (_pageDoneAt < 0f) _pageDoneAt = time;
                float read = Math.Min(2.6f, 0.7f + typer.Text.Length * 0.022f);
                if (time - _pageDoneAt > read && time - _lastPress > 0.4f) { input.Tap(Keys.E); _lastPress = time; }
                return;
            }
            if (session.Pitch.Lineup)
            {
                // CHANGELING lineup: look at each design, then start (a lineup-only stage just stays).
                _lineupTime += deltaTime;
                if (session.Pitch.Stage == "lineup") return;
                int want = (int)(_lineupTime / 2.2f);
                if (want > _lineupPresses && _lineupPresses < 2) { input.Tap(Keys.Right); _lineupPresses++; }
                else if (_lineupTime > 7.5f && time - _lastPress > 1f)
                {
                    // back to the scenario's design, then start
                    if (session.Pitch.Design != _scenario.Design) input.Tap(Keys.Right);
                    else input.Tap(Keys.Enter);
                    _lastPress = time;
                }
                return;
            }
            if (session.Pitch.Scene) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            if (pc.Action == TdPlayerAction.ItemGet)
            {
                if (pc.ActionTime > 2f && time - _lastPress > 0.6f) { input.Tap(Keys.E); _lastPress = time; }
                return;
            }
            if (session.Transition != TdTransition.None) return;
            if (_step >= _plan.Count) { Fight(world, session, player, input, deltaTime, time); return; }

            _stepTime += deltaTime;
            string[] parts = _plan[_step].Split('@');
            bool done = Run(world, session, player, pc, parts, input, deltaTime, time);
            if (done) NextStep();
        }

        private void NextStep()
        {
            Console.WriteLine($"[thornvale-bot] done {CurrentStep} after {_stepTime:0.0}s at t={_clock:0.0}");
            _step++;
            _stepTime = 0f;
            _stuckTimer = 0f;
        }

        private bool Run(World world, TdSession session, Entity player, TdPlayerComponent pc, string[] parts, BotInput input, float dt, float time)
        {
            string verb = parts[0].ToLowerInvariant();
            Vector2 me = TdQuery.Center(world, player);
            switch (verb)
            {
                case "wait": return _stepTime >= Arg(parts, 1, 1f);
                case "waitflag": return session.Has(parts.Length > 1 ? parts[1] : "") || _stepTime > Arg(parts, 2, 30f);
                case "warden":
                    if (!world.Query<Pitches.TdWardenComponent>().Any() && _stepTime > 1f) return true;
                    Warden(world, session, player, input, dt, time);
                    return _stepTime > 150f;
                case "fight":
                    // Enemies spawn a moment after a room scroll: give them time before calling the room clear.
                    if (!AnyEnemies(world) || _stepTime > Arg(parts, 1, 25f)) return _stepTime > 1.2f;
                    Fight(world, session, player, input, dt, time);
                    return false;
                case "boss":
                    if (!session.BossAlive && _stepTime > 1f && !world.Query<TdBossComponent>().Any()) return true;
                    Boss(world, session, player, pc, input, dt, time);
                    return _stepTime > 90f;
                case "loot":
                {
                    var drop = NearestPickup(world, me);
                    if (drop == null || _stepTime > 6f) return true;
                    WalkTo(world, session, me, drop.Value, input, dt);
                    return false;
                }
                case "go":
                {
                    var target = LocalTileCenter(session, new Point((int)Arg(parts, 1, 10), (int)Arg(parts, 2, 5)));
                    if (Vector2.Distance(me, target) < 3f || _stepTime > 10f) return true;
                    WalkTo(world, session, me, target, input, dt);
                    return false;
                }
                case "to":
                {
                    var target = TdSession.TileCenter(new Point((int)Arg(parts, 1, 10), (int)Arg(parts, 2, 5)));
                    if (Vector2.Distance(me, target) < 4f) return true;
                    if (_stepTime > Arg(parts, 3, 40f)) { Console.WriteLine($"[thornvale-bot] timeout {CurrentStep} at {TdSession.TileAt(me)}"); return true; }
                    // Things in the way get the sword (bushes, grass, nearby enemies) so the route never stalls.
                    if (!session.HeroSmall && NearEnemy(world, me, 22f, out var foe)) { FaceToward(input, TdQuery.Center(world, foe) - me); if (time - _lastPress > 0.3f) { input.Tap(Keys.J); _lastPress = time; } return false; }
                    WalkTo(world, session, me, target, input, dt);
                    return false;
                }
                case "exit":
                {
                    var dir = Dir(parts.Length > 1 ? parts[1] : "E");
                    if (_stepTime > 0.3f && session.Room != _exitFrom) { _exitFrom = new Point(-99, -99); return true; }
                    if (_stepTime <= dt * 1.5f) _exitFrom = session.Room;
                    var target = EdgeTarget(session, me, dir);
                    var off = me - target;
                    if (Vector2.Dot(off, dir) > -6f && MathF.Abs(Vector2.Dot(off, new Vector2(-dir.Y, dir.X))) < 5f) Hold(input, dir);
                    else WalkTo(world, session, me, target, input, dt);
                    return _stepTime > 12f;
                }
                case "stairs":
                {
                    if (_stepTime <= dt * 1.5f) _stairsArea = session.Area?.Id;
                    if (session.Area?.Id != _stairsArea) return true;
                    var stairs = FindTile(session, TdTiles.Stairs, me);
                    if (stairs == null || _stepTime > 10f) return true;
                    WalkTo(world, session, me, TdSession.TileCenter(stairs.Value), input, dt);
                    return false;
                }
                case "face":
                    if (_stepTime < 0.06f) { Hold(input, Dir(parts.Length > 1 ? parts[1] : "S")); return false; }
                    return true;
                case "gim": return Press(input, Keys.I, time) && _stepTime > Arg(parts, 1, 0.3f);
                case "pow": return Press(input, Keys.G, time) && _stepTime > Arg(parts, 1, 0.3f);
                case "take":
                {
                    // IMPRINT: walk up to the nearest creature (or left-behind trait) with that trait and copy it.
                    string want = parts.Length > 1 ? parts[1].ToUpperInvariant() : null;
                    if (world.TryGetComponent<Imprint.Components.ImprintCarrierComponent>(player, out var carried) && carried.Trait == want && want != null) return _stepTime > 0.4f;
                    Vector2? src = null;
                    foreach (var e in world.Query<Imprint.Components.ImprintSourceComponent, PositionComponent>())
                    {
                        if (want != null && world.GetComponent<Imprint.Components.ImprintSourceComponent>(e).Trait != want) continue;
                        if (world.TryGetComponent<TdEnemyComponent>(e, out var en) && en.Dying) continue;
                        var at = world.HasComponent<Powers.TdTraitOrbComponent>(e) ? world.GetComponent<PositionComponent>(e).Value : TdQuery.Center(world, e);
                        if (src == null || Vector2.Distance(at, me) < Vector2.Distance(src.Value, me)) src = at;
                    }
                    if (src == null || _stepTime > Arg(parts, 2, 8f)) return true;
                    if (Vector2.Distance(src.Value, me) > 28f) WalkTo(world, session, me, src.Value, input, dt);
                    else if (time - _lastPress > 0.35f) { input.Tap(Keys.G); _lastPress = time; }
                    return false;
                }
                case "hold":
                {
                    // hold@DIR@seconds[@X@Y]: hold a direction (pushing, wading, riding the wind); stops early once tile X,Y is an open gate.
                    if (parts.Length > 4 && session.Tile((int)Arg(parts, 3, 0), (int)Arg(parts, 4, 0)) == TdTiles.GateOpen) return true;
                    if (_stepTime < Arg(parts, 2, 1f)) { Hold(input, Dir(parts.Length > 1 ? parts[1] : "S")); return false; }
                    return true;
                }
                case "zap":
                    if (!AnyEnemies(world) || _stepTime > Arg(parts, 1, 12f)) return _stepTime > 1.2f;
                    Zap(world, session, player, me, input, dt, time);
                    return false;
                case "swing": return Press(input, Keys.J, time);
                case "seed": return Press(input, Keys.L, time);
                case "dash": return Press(input, Keys.K, time);
                case "hook": return Press(input, Keys.U, time) && _stepTime > 0.6f;
                case "talk": return Press(input, Keys.E, time);
                case "confirm": return Press(input, Keys.Enter, time);
                case "map": return Press(input, Keys.Tab, time);
                case "cut":
                {
                    var grass = NearestTile(session, me, c => TdTiles.IsCuttable(c) && c != TdTiles.BushStairs, 90f);
                    if (grass == null || _stepTime > 3.5f) return true;
                    var gc = TdSession.TileCenter(grass.Value);
                    if (Vector2.Distance(me, gc) > 15f) WalkTo(world, session, me, gc, input, dt);
                    else { FaceToward(input, gc - me); if (time - _lastPress > 0.3f) { input.Tap(Keys.J); _lastPress = time; } }
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Gimmick combat for footage: line up with the nearest enemy (same row or column, 2-6 tiles away), aim and press
        /// the gimmick (BIND skips the enemy already tied), then sword enemies that are dazed or tied up.
        /// </summary>
        private void Zap(World world, TdSession session, Entity player, Vector2 me, BotInput input, float dt, float time)
        {
            int pendingId = session.Gim.Pending.Kind == Gimmicks.TdBindEnd.Kinds.Enemy ? session.Gim.Pending.EntityId : -1;
            Entity target = null, dazed = null;
            float best = float.MaxValue, bestDazed = float.MaxValue;
            foreach (var e in world.Query<TdEnemyComponent>())
            {
                if (world.GetComponent<TdEnemyComponent>(e).Dying) continue;
                float d = Vector2.Distance(me, TdQuery.Center(world, e));
                if (world.HasComponent<ECS_Base.Mechanics.Combat.Components.ActionLockComponent>(e) && d < bestDazed) { bestDazed = d; dazed = e; }
                if (e.Id == pendingId || world.HasComponent<Gimmicks.TdPullComponent>(e)) continue;
                if (d < best) { best = d; target = e; }
            }
            if (dazed != null && bestDazed < 30f)
            {
                FaceToward(input, TdQuery.Center(world, dazed) - me);
                if (time - _lastPress > 0.3f) { input.Tap(Keys.J); _lastPress = time; }
                return;
            }
            if (target == null) { Fight(world, session, player, input, dt, time); return; }
            Vector2 t = TdQuery.Center(world, target);
            Vector2 off = me - t;
            bool rowAligned = MathF.Abs(off.Y) <= MathF.Abs(off.X);
            float along = rowAligned ? off.X : off.Y, across = rowAligned ? off.Y : off.X;
            if (MathF.Abs(across) < 6f && MathF.Abs(along) > 26f && MathF.Abs(along) < 100f)
            {
                var aim = rowAligned ? new Vector2(-MathF.Sign(along), 0) : new Vector2(0, -MathF.Sign(along));
                Hold(input, aim);
                if (time - _lastPress > 0.45f && session.Gim.Cooldown <= 0f) { input.Tap(Keys.I); _lastPress = time; }
                return;
            }
            float keep = Math.Clamp(MathF.Abs(along), 40f, 80f) * (along < 0 ? -1f : 1f);
            var spot = rowAligned ? new Vector2(t.X + keep, t.Y) : new Vector2(t.X, t.Y + keep);
            var room = session.ActiveRect;
            room.Inflate(-24, -24); // never line up outside the room (that walks you out of it)
            spot = new Vector2(Math.Clamp(spot.X, room.Left, room.Right), Math.Clamp(spot.Y, room.Top, room.Bottom));
            WalkTo(world, session, me, spot, input, dt);
        }

        private Point _exitFrom = new Point(-99, -99);
        private string _stairsArea;

        private bool Press(BotInput input, Keys key, float time)
        {
            if (_stepTime < 0.02f) return false;
            if (_stepTime < 0.12f) { input.Hold(key, true); return false; }
            return _stepTime > 0.25f;
        }

        private static float Arg(string[] parts, int i, float fallback) =>
            parts.Length > i && float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;

        // ------------------------------------------------------------------ movement

        private static Vector2 Dir(string d) => d.ToUpperInvariant() switch
        {
            "N" => -Vector2.UnitY, "S" => Vector2.UnitY, "E" => Vector2.UnitX, "W" => -Vector2.UnitX,
            "NE" => Vector2.Normalize(new Vector2(1, -1)), "NW" => Vector2.Normalize(new Vector2(-1, -1)),
            "SE" => Vector2.Normalize(new Vector2(1, 1)), "SW" => Vector2.Normalize(new Vector2(-1, 1)),
            _ => Vector2.UnitY,
        };

        private static void Hold(BotInput input, Vector2 dir)
        {
            if (dir.X < -0.3f) input.Hold(Keys.A, true);
            if (dir.X > 0.3f) input.Hold(Keys.D, true);
            if (dir.Y < -0.3f) input.Hold(Keys.W, true);
            if (dir.Y > 0.3f) input.Hold(Keys.S, true);
        }

        private static void FaceToward(BotInput input, Vector2 d)
        {
            if (d.LengthSquared() < 0.01f) return;
            d.Normalize();
            float a = MathF.Atan2(d.Y, d.X);
            float snapped = MathF.Round(a / MathHelper.PiOver4) * MathHelper.PiOver4;
            Hold(input, new Vector2(MathF.Cos(snapped), MathF.Sin(snapped)));
        }

        private static Vector2 LocalTileCenter(TdSession session, Point local) =>
            TdSession.TileCenter(new Point(session.Room.X * TdTiles.RoomW + local.X, session.Room.Y * TdTiles.RoomH + local.Y));

        private static Vector2 EdgeTarget(TdSession session, Vector2 me, Vector2 dir)
        {
            // The open tile on that edge closest to the player.
            var origin = new Point(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH);
            Vector2 best = me + dir * 400f;
            float bestD = float.MaxValue;
            for (int i = 0; i < (dir.X != 0 ? TdTiles.RoomH : TdTiles.RoomW); i++)
            {
                Point p = dir.X > 0 ? new Point(origin.X + TdTiles.RoomW - 1, origin.Y + i)
                    : dir.X < 0 ? new Point(origin.X, origin.Y + i)
                    : dir.Y > 0 ? new Point(origin.X + i, origin.Y + TdTiles.RoomH - 1)
                    : new Point(origin.X + i, origin.Y);
                if (TdTiles.BlocksWalker(session.Tile(p))) continue;
                var c = TdSession.TileCenter(p);
                float d = Vector2.DistanceSquared(c, me);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>Walks toward <paramref name="target"/> along a BFS route over the room's tiles.</summary>
        private void WalkTo(World world, TdSession session, Vector2 me, Vector2 target, BotInput input, float dt)
        {
            var next = NextWaypoint(session, me, target);
            Vector2 d = next - me;
            if (d.LengthSquared() < 1f) d = target - me;
            // unstick: if not moving, sidestep
            if (Vector2.Distance(me, _lastPos) < 0.2f) _stuckTimer += dt; else _stuckTimer = 0f;
            _lastPos = me;
            if (_stuckTimer > 0.5f) { d += new Vector2(-d.Y, d.X) * 1.5f; _path = null; if (_stuckTimer > 1.2f) _stuckTimer = 0f; }
            HoldVector(input, d);
        }

        private static void HoldVector(BotInput input, Vector2 d)
        {
            if (d.LengthSquared() < 0.01f) return;
            d.Normalize();
            if (d.X < -0.38f) input.Hold(Keys.A, true);
            if (d.X > 0.38f) input.Hold(Keys.D, true);
            if (d.Y < -0.38f) input.Hold(Keys.W, true);
            if (d.Y > 0.38f) input.Hold(Keys.S, true);
        }

        /// <summary>Route blocking as the hero has it now (small: root cracks open, grass is a wall; STONE wades water).</summary>
        private static bool Blocks(TdSession session, char c)
        {
            if (c == TdTiles.Water && session.HeroWadesWater) return false;
            if (session.HeroSmall) return c == TdTiles.Grass || (TdTiles.BlocksPlayer(c) && c != TdTiles.Crack);
            return TdTiles.BlocksPlayer(c);
        }

        private List<Point> _path;
        private Point _pathGoal = new Point(-999, -999);
        private float _pathAge;

        /// <summary>Next tile center on a cached BFS route (whole open map, or the room), with ledge hops.</summary>
        private Vector2 NextWaypoint(TdSession session, Vector2 me, Vector2 target)
        {
            var start = TdSession.TileAt(me);
            var goal = TdSession.TileAt(target);
            if (start == goal) return target;
            _pathAge += 1f / 60f;
            int at = _path?.IndexOf(start) ?? -1;
            if (_path == null || goal != _pathGoal || _pathAge > 2f || at < 0)
            {
                _path = FindPath(session, start, goal);
                _pathGoal = goal;
                _pathAge = 0f;
                at = 0;
            }
            if (_path == null || _path.Count == 0) return target;
            if (at >= 0 && at + 1 < _path.Count) return TdSession.TileCenter(_path[at + 1]);
            return target;
        }

        public static List<Point> FindPath(TdSession session, Point start, Point goal)
        {
            var bounds = session.IsOpen ? new Rectangle(0, 0, session.Width, session.Height)
                : new Rectangle(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH, TdTiles.RoomW, TdTiles.RoomH);
            var prev = new Dictionary<Point, Point> { [start] = start };
            var queue = new Queue<Point>();
            queue.Enqueue(start);
            Point[] steps = { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) };
            bool found = false;
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                if (p == goal) { found = true; break; }
                foreach (var st in steps)
                {
                    var n = new Point(p.X + st.X, p.Y + st.Y);
                    if (st.Y == 1 && session.Tile(n) == TdTiles.Ledge) n = new Point(n.X, n.Y + 1); // hop
                    if (prev.ContainsKey(n) || !bounds.Contains(n)) continue;
                    char c = session.Tile(n);
                    if (n != goal && (Blocks(session, c) || c == TdTiles.Pit)) continue;
                    prev[n] = p;
                    queue.Enqueue(n);
                }
            }
            if (!found) return null;
            var path = new List<Point>();
            for (var cur = goal; cur != start; cur = prev[cur]) path.Add(cur);
            path.Add(start);
            path.Reverse();
            return path;
        }

        private static Point? FindTile(TdSession session, char tile, Vector2 me)
        {
            if (session.IsOpen) return NearestTile(session, me, c => c == tile, 200f);
            var origin = new Point(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH);
            for (int y = 0; y < TdTiles.RoomH; y++)
                for (int x = 0; x < TdTiles.RoomW; x++)
                    if (session.Tile(origin.X + x, origin.Y + y) == tile) return new Point(origin.X + x, origin.Y + y);
            return null;
        }

        private static Point? NearestTile(TdSession session, Vector2 me, Func<char, bool> match, float maxDistance)
        {
            var origin = session.IsOpen ? new Point(TdSession.TileAt(me).X - 14, TdSession.TileAt(me).Y - 10) : new Point(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH);
            int w = session.IsOpen ? 28 : TdTiles.RoomW, h = session.IsOpen ? 20 : TdTiles.RoomH;
            Point? best = null;
            float bestD = maxDistance * maxDistance;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Point(origin.X + x, origin.Y + y);
                    if (!match(session.Tile(p))) continue;
                    float d = Vector2.DistanceSquared(TdSession.TileCenter(p), me);
                    if (d < bestD) { bestD = d; best = p; }
                }
            return best;
        }

        private static Vector2? NearestPickup(World world, Vector2 me)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            foreach (var e in world.Query<TdPickupComponent, Movement.Components.PositionComponent>())
            {
                var p = world.GetComponent<Movement.Components.PositionComponent>(e).Value;
                float d = Vector2.DistanceSquared(p, me);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------------ combat

        private static bool NearEnemy(World world, Vector2 me, float radius, out Entity found)
        {
            found = null;
            foreach (var e in world.Query<TdEnemyComponent>())
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                if (en.Dying || en.BombOnly) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cy) && !cy.CanBeHit) continue;
                if (Vector2.Distance(TdQuery.Center(world, e), me) < radius) { found = e; return true; }
            }
            return false;
        }

        private static bool AnyEnemies(World world)
        {
            foreach (var e in world.Query<TdEnemyComponent>())
                if (!world.GetComponent<TdEnemyComponent>(e).Dying) return true;
            return false;
        }

        private void Fight(World world, TdSession session, Entity player, BotInput input, float dt, float time)
        {
            Vector2 me = TdQuery.Center(world, player);
            Entity target = null;
            float bestD = float.MaxValue;
            foreach (var e in world.Query<TdEnemyComponent>())
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                if (en.Dying) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cy) && !cy.CanBeHit) continue;
                float d = Vector2.DistanceSquared(TdQuery.Center(world, e), me);
                if (d < bestD) { bestD = d; target = e; }
            }
            if (target == null) { if (AnyEnemies(world)) Strafe(input, dt); return; }
            var enemy = world.GetComponent<TdEnemyComponent>(target);
            Vector2 tc = TdQuery.Center(world, target);
            Vector2 to = tc - me;
            float dist = to.Length();

            if (enemy.BombOnly)
            {
                if (session.Save.HasSeeds && session.Save.Seeds > 0 && dist < 30f && time - _lastPress > 1.5f) { input.Tap(Keys.L); _lastPress = time; }
                HoldVector(input, -to); // keep away
                return;
            }
            bool tell = (world.TryGetComponent<LeapAttackComponent>(target, out var leap) && (leap.IsWindingUp || leap.IsLeaping));
            if (tell && dist < 40f)
            {
                // sidestep the leap
                HoldVector(input, new Vector2(-to.Y, to.X) - to * 0.3f);
                return;
            }
            Vector2 approach = tc;
            if (world.TryGetComponent<FrontGuardComponent>(target, out var guard) && !world.HasComponent<ActionLockComponent>(target))
            {
                // flank: aim for the side of the shield
                var side = new Vector2(-guard.Facing.Y, guard.Facing.X);
                approach = tc + side * 16f - guard.Facing * 6f;
            }
            if (dist > 17f || Vector2.Distance(approach, tc) > 1f && Vector2.Distance(me, approach) > 6f)
            {
                WalkTo(world, session, me, approach, input, dt);
                if (dist < 20f && time - _lastPress > 0.35f) { FaceToward(input, to); input.Tap(Keys.J); _lastPress = time; }
                return;
            }
            FaceToward(input, to);
            if (time - _lastPress > 0.3f) { input.Tap(Keys.J); _lastPress = time; }
        }

        /// <summary>
        /// GRINDBACK: take the first ram in FEATHER (it throws you, for the footage), then turn to STONE and stand on the
        /// ram line; when it flips, walk up and swing until it rights itself.
        /// </summary>
        private void Grindback(World world, TdSession session, Entity player, TdPlayerComponent pc, Entity boss, TdBossComponent b, Vector2 bc, Vector2 me,
            BotInput input, float dt, float time)
        {
            bool stone = Gimmicks.TdGimmickSystem.IsStone(world);
            if (pc.HurtFlash > 0f) _grindHit = true;
            bool wantStone = _grindHit || _stepTime > 14f;
            Vector2 to = bc - me;
            if (b.State == TdBossState.Stunned)
            {
                if (to.Length() > 20f) WalkTo(world, session, me, bc, input, dt);
                else { FaceToward(input, to); if (time - _lastPress > 0.28f) { input.Tap(Keys.J); _lastPress = time; } }
                return;
            }
            if (stone != wantStone && pc.Action == TdPlayerAction.Free && time - _lastPress > 0.5f) { input.Tap(Keys.I); _lastPress = time; return; }
            // Hold a spot in the open middle of the room (away from the pits), facing the boss.
            var room = TdSession.RoomRect(session.Room);
            var spot = new Vector2(room.Center.X + (bc.X < room.Center.X ? 40f : -40f), room.Top + 56f);
            if (Vector2.Distance(me, spot) > 6f && b.State != TdBossState.Charge) WalkTo(world, session, me, spot, input, dt);
        }

        private bool _grindHit;

        private void Strafe(BotInput input, float dt)
        {
            _strafeTimer -= dt;
            if (_strafeTimer <= 0f) { _strafe = -_strafe; _strafeTimer = 0.8f; }
            HoldVector(input, _strafe);
        }

        private void Boss(World world, TdSession session, Entity player, TdPlayerComponent pc, BotInput input, float dt, float time)
        {
            // (GRINDBACK is handled in its own method below.)
            Vector2 me = TdQuery.Center(world, player);
            Entity boss = null;
            foreach (var e in world.Query<TdBossComponent>()) { boss = e; break; }
            if (boss == null) { Fight(world, session, player, input, dt, time); return; }
            var b = world.GetComponent<TdBossComponent>(boss);
            var enemy = world.GetComponent<TdEnemyComponent>(boss);
            Vector2 bc = TdQuery.Center(world, boss);
            Vector2 to = bc - me;
            float dist = to.Length();
            if (enemy.Kind == TdEnemyKind.Grindback) { Grindback(world, session, player, pc, boss, b, bc, me, input, dt, time); return; }
            if (enemy.Kind == TdEnemyKind.BrambleBeetle)
            {
                switch (b.State)
                {
                    case TdBossState.Stunned:
                        if (dist > 20f) WalkTo(world, session, me, bc, input, dt);
                        else { FaceToward(input, to); if (time - _lastPress > 0.28f) { input.Tap(Keys.J); _lastPress = time; } }
                        break;
                    case TdBossState.Windup:
                    case TdBossState.Charge:
                    {
                        // leave the charge line
                        var f = b.State == TdBossState.Charge ? b.Direction : Vector2.Normalize(-to);
                        var side = new Vector2(-f.Y, f.X);
                        if (Vector2.Dot(side, me - bc) < 0) side = -side;
                        HoldVector(input, side);
                        break;
                    }
                    default:
                        if (session.Save.HasSeeds && session.Save.Seeds > 0 && dist < 44f && dist > 20f && time - _lastPress > 2.5f)
                        { FaceToward(input, to); input.Tap(Keys.L); _lastPress = time; }
                        else if (dist < 50f) HoldVector(input, -to);
                        else Strafe(input, dt);
                        break;
                }
                return;
            }
            // MIRE MOTH
            if (b.State == TdBossState.Grounded)
            {
                if (dist > 18f) WalkTo(world, session, me, bc, input, dt);
                else { FaceToward(input, to); if (time - _lastPress > 0.28f) { input.Tap(Keys.J); _lastPress = time; } }
                return;
            }
            // flying: line up a straight 8-way throw, then hook
            float a = MathF.Atan2(to.Y, to.X);
            float snapped = MathF.Round(a / MathHelper.PiOver4) * MathHelper.PiOver4;
            float off = MathF.Abs(MathHelper.WrapAngle(a - snapped));
            if (dist < TdTuning.HookRange - 6f && off < 0.12f && pc.Action == TdPlayerAction.Free && time - _lastPress > 0.8f)
            {
                FaceToward(input, to);
                input.Tap(Keys.U);
                _lastPress = time;
                return;
            }
            // move to a spot about 60 px away, on a straight line from the moth
            Vector2 want = bc + Vector2.Normalize(-to) * 60f;
            float best = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var d = new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4));
                var spot = bc + d * 56f;
                if (!TdSession.RoomRect(session.Room).Contains(spot) || TdTiles.BlocksPlayer(session.Tile(TdSession.TileAt(spot)))) continue;
                float dd = Vector2.DistanceSquared(spot, me);
                if (dd < best) { best = dd; want = spot; }
            }
            WalkTo(world, session, me, want, input, dt);
        }
    
        // ------------------------------------------------------------------ round 4 pitches

        public static readonly string[] LampPlan =
        {
            "wait@1.2", "to@15@14", "face@E", "talk", "wait@0.6",
            "to@22@16", "face@E", "talk", "wait@0.4",
            "to@6@14", "face@N", "talk", "wait@0.6",
            "to@38@14", "face@N", "talk", "wait@0.6",
            "to@51@8", "stairs", "wait@0.8",
            "fight@6", "exit@N", "to@17@18", "face@N", "talk", "wait@0.6",
            "exit@E", "fight@25", "loot", "exit@W", "to@10@11", "face@N", "talk", "wait@0.4",
            "exit@N", "to@13@4", "face@N", "swing", "wait@0.8", "exit@E", "warden", "wait@1.0", "stairs", "wait@1.0",
        };
        public static readonly string[] LampEndPlan =
        {
            "to@29@14", "face@E", "talk", "wait@7",
            "to@27@5", "face@N", "talk", "wait@0.6", "to@15@14", "face@E", "talk", "wait@1",
            "to@22@16", "face@E", "talk", "to@38@14", "face@N", "talk", "wait@3",
        };
        public static readonly string[] LampBossPlan = { "wait@0.5", "warden", "wait@1.0", "stairs", "wait@1.0" };
        public static readonly string[] LampDarkPlan = { "wait@0.8", "to@17@18", "face@N", "talk", "wait@0.5", "exit@E", "fight@25", "loot", "exit@W", "to@10@11", "face@N", "talk", "exit@N", "wait@1" };

        public static readonly string[] ChangelingPlan =
        {
            "wait@1", "to@4@7", "face@N", "talk", "wait@0.4",
            "to@12@9", "face@N", "talk", "wait@0.3",
            "take@HOP@20", "to@11@9", "face@N", "talk", "wait@0.3",
            "to@13@15", "face@E", "pow@1.0", "wait@0.3",
            "to@19@13", "face@N", "talk", "wait@0.3",
            "to@23@6", "face@E", "pow@1.0", "face@E", "pow@1.0", "wait@0.3",
            "take@SPARK@10", "to@29@5", "face@N", "pow@1.0", "waitflag@cg:beacon@8", "wait@1.5",
            "to@22@9", "to@19@13", "face@N", "talk", "wait@0.3",
            "take@HOP@25", "to@34@14", "to@34@15", "face@E", "talk", "wait@4",
        };

        public static readonly string[] TownPlan =
        {
            "wait@1", "to@33@9", "face@E", "talk", "wait@0.5",
            "to@19@10", "face@W", "talk", "wait@0.5",
            "to@23@13", "face@S", "talk", "wait@0.5",
            "to@8@11", "to@7@13", "waitflag@wt:stopped@40", "wait@1.5",
            "to@20@17", "stairs", "wait@1.5",
            "to@25@12", "face@N", "talk", "wait@0.5", "to@20@12", "wait@1", "to@30@12", "wait@3",
        };

        public static string[] PitchPlan(Pitches.TdPitch pitch, string stage) => (pitch, stage ?? "") switch
        {
            (Pitches.TdPitch.Lamplighter, "boss") => LampBossPlan,
            (Pitches.TdPitch.Lamplighter, "dark") => LampDarkPlan,
            (Pitches.TdPitch.Lamplighter, "lamp") => LampEndPlan,
            (Pitches.TdPitch.Lamplighter, _) => LampPlan.Concat(LampEndPlan).ToArray(),
            (Pitches.TdPitch.Changeling, "lineup") => new[] { "wait@60" },
            (Pitches.TdPitch.Changeling, _) => ChangelingPlan,
            (Pitches.TdPitch.WalkingTown, "scene") => new[] { "wait@60" },
            (Pitches.TdPitch.WalkingTown, "scout") => new[] { "wait@1", "to@25@12", "face@N", "talk", "wait@0.5", "to@20@12", "wait@1", "to@30@12", "wait@3" },
            (Pitches.TdPitch.WalkingTown, _) => TownPlan,
            _ => Tour,
        };

        /// <summary>THE HUSH WARDEN: strike it while it is solid, leave the sweep line, hide in the gap of each fog wall.</summary>
        private void Warden(World world, TdSession session, Entity player, BotInput input, float dt, float time)
        {
            Vector2 me = TdQuery.Center(world, player);
            Entity real = null; Pitches.TdWardenComponent w = default;
            Entity decoy = null;
            foreach (var e in world.Query<Pitches.TdWardenComponent>())
            {
                var c = world.GetComponent<Pitches.TdWardenComponent>(e);
                if (c.Decoy) { if (decoy == null && !world.GetComponent<TdEnemyComponent>(e).Dying) decoy = e; continue; }
                real = e; w = c;
            }
            if (real == null) return;
            var room = TdSession.RoomRect(session.Room);
            Vector2 bc = TdQuery.Center(world, real), to = bc - me;
            float dist = to.Length();
            void Strike(Vector2 at)
            {
                var d = at - me;
                if (d.Length() > 18f) WalkTo(world, session, me, at, input, dt);
                else { FaceToward(input, d); if (time - _lastPress > 0.28f) { input.Tap(Keys.J); _lastPress = time; } }
            }
            switch (w.State)
            {
                case Pitches.TdWardenState.Rest:
                case Pitches.TdWardenState.Drink:
                    Strike(bc);
                    return;
                case Pitches.TdWardenState.Orbit:
                    // pop one false image first (for the footage), then the real one
                    if (decoy != null && !_wardenDecoyHit) { Strike(TdQuery.Center(world, decoy)); if (world.GetComponent<TdEnemyComponent>(decoy).Dying) _wardenDecoyHit = true; }
                    else Strike(bc);
                    return;
                case Pitches.TdWardenState.Tell:
                case Pitches.TdWardenState.Sweep:
                {
                    var side = new Vector2(-w.Aim.Y, w.Aim.X);
                    if (Vector2.Dot(side, me - bc) < 0) side = -side;
                    if (room.Contains(me + side * 20f)) HoldVector(input, side); else HoldVector(input, -side);
                    return;
                }
                case Pitches.TdWardenState.Dark:
                    if (w.WaveOn)
                    {
                        float across = w.WaveVertical ? room.Top + w.WaveGap : room.Left + w.WaveGap;
                        var spot = w.WaveVertical ? new Vector2(me.X, across) : new Vector2(across, me.Y);
                        if (Vector2.Distance(spot, me) > 4f) WalkTo(world, session, me, spot, input, dt);
                    }
                    return;
                default:
                    if (dist < 44f) HoldVector(input, -to);
                    else if (dist > 80f) WalkTo(world, session, me, bc, input, dt);
                    else Strafe(input, dt);
                    return;
            }
        }

        private bool _wardenDecoyHit;
}
}
