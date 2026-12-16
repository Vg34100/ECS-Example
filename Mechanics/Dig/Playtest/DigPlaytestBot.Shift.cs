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
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Shift part of the footage bot: digs toward ore near its path for <c>levelfor</c> seconds (drill bursts so
    /// the fuel gauge moves), follows a cheapest dig-path (air cheap, rock dearer, bedrock / magma never) to the
    /// lift, presses F, lingers on the panel, refills and patches up at a station, then GO DEEPER until it has
    /// done that <c>deeper</c> times and CLOCKs OUT.
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private float _nextProp, _nextShiftBomb;
        private int _propSupports;
        private World _shiftWorld;
        private float _levelStart, _nextPlan, _panelSince, _nextPanelAct;
        private int _deepersTaken;
        private bool _refilled, _healed;
        private readonly List<Vector2> _path = new List<Vector2>();
        private const int PathCell = 4;
        private DigThiefBot _thief;
        private float _nextTravelLog;

        private void StepShift(World world, float time, float dt, DigLevelComponent level, DigScreenComponent screen, BotInput input)
        {
            if (!ReferenceEquals(world, _shiftWorld))
            {
                _shiftWorld = world;
                _levelStart = time;
                _nextPlan = 0f;
                _panelSince = -1f;
                _refilled = _healed = false;
                _path.Clear();
                ResetReasons();
                _levelStartPos = null;
            }
            if (screen.Paused || level.Leaving) return;
            if (DigFootageHold.IsHeld(world)) return; // lineup footage: hands off
            if (_name == "thief") { (_thief ??= new DigThiefBot()).Step(world, time - _levelStart, dt, input); return; }
            if (_name.StartsWith("bombs-")) { (_bombs ??= new DigBombBot(_name)).Step(world, time - _levelStart, dt, input); return; }

            if (level.PanelOpen)
            {
                StepPanel(time, level, input);
                return;
            }
            _panelSince = -1f;
            if (_scenario.Stay > 0f && time - _levelStart < _scenario.Stay) return; // footage: stand still, let the cave-in come
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), world.GetComponent<ColliderComponent>(player));
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);
            Vector2 lift = pos;
            foreach (var e in world.Query<DigLiftComponent, PositionComponent>()) lift = world.GetComponent<PositionComponent>(e).Value + new Vector2(5, 9);

            float onLevel = time - _levelStart;
            if (_name == "travel" && time >= _nextTravelLog)
            {
                _nextTravelLog = time + 2f;
                float hp = world.TryGetComponent<ECS_Base.Mechanics.Stats.Components.StatsComponent>(player, out var st) ? st.Health : 0f;
                Console.WriteLine($"[dig-threat] t={onLevel:0.0} hp={hp:0.#} at ({pos.X:0},{pos.Y:0}) lift {Vector2.Distance(pos, lift):0} px");
            }
            // Bot "reasons": detour to a visible pocket, mine it, fight its guard, leave when the rock starts to fall.
            Vector2 goal = lift;
            bool detour = false, atPocket = false, fightingGuard = false;
            bool reasons = _name == "reasons" || _name == "clarity";
            if (_name == "clarity")
            {
                if (ClarityGoal(world, pos, dig, time, onLevel, out var clarityGoal, out atPocket, out fightingGuard)) { goal = clarityGoal; detour = true; }
                if (DigWorldUtils.TryGetRun(world, out _, out var runNow) && runNow.Kills > 0) Beat("kill" + runNow.Kills, time);
            }
            else if (_name == "reasons" && ReasonsGoal(world, map, pos, dig, time, onLevel, out var pocketGoal, out atPocket)) { goal = pocketGoal; detour = true; }
            else if (_name == "critters") { goal = CrittersGoal(pos, onLevel); detour = true; reasons = true; }
            bool leaveNow = !reasons ? onLevel > _scenario.LevelFor : !detour;
            if (DigShiftSystem.NearLift(world, bounds) && leaveNow)
            {
                if (((int)(time * 4)) % 2 == 0) input.Tap(Keys.F);
                input.MousePosition = CameraSystem.WorldToScreen(world, lift);
                return;
            }

            if (time >= _nextPlan || _stuck > 1.2f || Vector2.Distance(goal, _planGoal) > 12f)
            {
                _planGoal = goal;
                Plan(map, pos, goal);
                _nextPlan = time + 1.2f;
                if (_stuck > 1.2f) _stuck = 0f;
            }
            while (_path.Count > 1 && Vector2.Distance(_path[0], pos) < 6f) _path.RemoveAt(0);
            var target = _path.Count > 0 ? _path[0] : goal;

            // Early on, ore close to the path is worth a detour (bot reasons: only the pocket it went for).
            bool mining = reasons ? atPocket && !fightingGuard : onLevel < _scenario.LevelFor;
            var ore = reasons ? (mining ? PocketOre(map, pos) : null) : mining ? NearestBar(world, pos, 40f) ?? NearestOre(map, pos, 30) : null;
            if (ore.HasValue && time >= _ignoreOreUntil) target = ore.Value;
            if (fightingGuard && Vector2.Distance(goal, pos) < 40f) target = goal; // close in on the guard itself
            if (reasons) target = DodgeRockfall(world, pos, target);

            var aim = target - pos;
            int walk = Math.Abs(aim.X) > 2f ? Math.Sign(aim.X) : 0;
            DigToolType tool = DigToolType.Pickaxe;
            bool hold = false, grapple = false;
            if (mining && !reasons && ((int)(onLevel / 2.5f)) % 3 == 1 && dig.Fuel > 0f) { tool = DigToolType.Drill; hold = true; }
            // Travelling through dirt: the drill (it burns fuel, so the gauge moves); stone needs the pickaxe.
            var ahead = aim.LengthSquared() > 0.01f ? pos + Vector2.Normalize(aim) * 9f : pos;
            if (!mining && dig.Fuel > 0f && DigWorldUtils.GetCell(map, (int)ahead.X, (int)ahead.Y) == DigCellType.Dirt) { tool = DigToolType.Drill; hold = true; }
            if (aim.Y < -14f && !dig.GrappleAttached && time >= _nextGrapple)
            {
                var up = aim; up.Normalize();
                if (DigWorldUtils.TryRaycastSolid(map, pos, up, dig.GrappleRange, out var hit) && hit.Y < pos.Y - 10) { tool = DigToolType.Grapple; grapple = true; }
            }
            if (dig.GrappleAttached && aim.Y < -4f) { tool = DigToolType.Grapple; grapple = true; } // keep hanging while it pulls
            if (aim.Y < -5f && time >= _nextJump && !dig.GrappleAttached) { Jump(time); _nextJump = time + 0.45f; }

            float moved = Math.Abs(pos.X - _lastX) + Math.Abs(pos.Y - _lastY);
            _stuck = moved < 0.15f ? _stuck + dt : 0f;
            _lastX = pos.X; _lastY = pos.Y;
            if (_stuck > 2.5f) _ignoreOreUntil = time + 4f;

            if (_stuck > 0.5f && !grapple)
            {
                // Wedged on a lip the path squeezed past: chop around the body (side, low side, up, down) and hop.
                int side = walk != 0 ? walk : (((int)(time * 0.7f)) % 2 == 0 ? 1 : -1);
                var chops = new[] { new Vector2(side, -0.2f), new Vector2(side, 0.7f), new Vector2(side * 0.3f, -1f), new Vector2(0f, 1f) };
                aim = chops[((int)(_stuck * 3.5f)) % chops.Length];
                tool = DigToolType.Pickaxe;
                hold = false;
                if (time >= _nextJump) { Jump(time); _nextJump = time + 0.6f; }
            }
            // Something that bites is in reach: turn and swing the pickaxe at it (bats otherwise chip the bot to death).
            bool fighting = false;
            // Critter footage: hands off for the first 16 s so every enemy gets to do its job on camera.
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>())
            {
                if (_name == "critters" && onLevel < 16f) break;
                var enemyAt = world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 3);
                if (Vector2.Distance(enemyAt, pos) > 16f) continue;
                aim = enemyAt - pos;
                tool = DigToolType.Pickaxe;
                hold = false;
                grapple = false;
                fighting = true;
                break;
            }
            // Critter footage: now and then drill the dirt patch in the floor (the drill is loud: the listener worm comes for it).
            if (_name == "critters" && !fighting && !_scenario.NoFloorDrill && ((int)(onLevel / 1.5f)) % 3 == 2 && _levelStartPos.HasValue && MathF.Abs(pos.X - _levelStartPos.Value.X) < 14f) { aim = new Vector2(0f, 1f); tool = dig.Fuel > 0f ? DigToolType.Drill : DigToolType.Pickaxe; hold = dig.Fuel > 0f; grapple = false; }
            if (!DigLicenses.Allows(dig.Licenses, tool)) { tool = DigToolType.Pickaxe; grapple = false; } // licenses: pickaxe-only shifts
            if (aim.LengthSquared() < 0.01f) aim = new Vector2(0f, 1f);
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 40f);
            if (walk < 0) input.Hold(Keys.A, true);
            if (walk > 0) input.Hold(Keys.D, true);
            bool handsOff = _name == "critters" && onLevel < 16f && !hold; // hands off (no stray swings)
            // Footage of the tool keys: a scanner ping whenever it is ready (after 2 s on a level), a prop every 14 s.
            if (onLevel > 2f && dig.ScanCooldown <= 0f && DigLicenses.Allows(dig.Licenses, DigToolType.Scanner)) DigBotTools.Hold(input, DigControls.Scan, true);
            if (onLevel > 4f && dig.Bombs > 0 && time >= _nextShiftBomb && DigLicenses.Allows(dig.Licenses, DigToolType.Bomb) && _name != "critters") { DigBotTools.Hold(input, DigControls.Bomb, true); _nextShiftBomb = time + 11f; }
            if (onLevel > 6f && dig.Supports > 0 && dig.IsGrounded && time >= _nextProp) { input.MousePosition = CameraSystem.WorldToScreen(world, pos + new Vector2(dig.Facing * 6f, -12f)); DigBotTools.Hold(input, DigControls.Prop, true); _nextProp = time + 2f; _propSupports = dig.Supports; }
            if (dig.Supports < _propSupports) { _nextProp = time + 14f; _propSupports = dig.Supports; } // placed: wait longer (a refused prop retries in 2 s)
            if (grapple)
            {
                // Press to fire, keep holding while the line pulls.
                bool fire = !dig.GrappleAttached;
                if (fire) _nextGrapple = time + 1.2f;
                DigBotTools.Hold(input, DigToolType.Grapple, true);
            }
            else if (!handsOff) DigBotTools.Hold(input, tool, hold || fighting || ((int)(time * 6f)) % 2 == 0);
            if (time < _jumpHoldUntil) input.Hold(Keys.Space, true); // held jumps (a tap is a short hop)
        }

        private void StepPanel(float time, DigLevelComponent level, BotInput input)
        {
            if (_name == "reasons" || _name == "clarity") { StepReasonsPanel(time, level, input); return; }
            if (_panelSince < 0f) { _panelSince = time; _nextPanelAct = time + 1.6f; } // linger: the panel reads on film
            var rows = DigLiftPanel.Choices(level);
            DigLiftChoice want;
            if (level.Station && !_refilled) want = DigLiftChoice.RefillFuel;
            else if (level.Station && !_healed) want = DigLiftChoice.Heal;
            else want = _deepersTaken < _scenario.Deeper && !level.Last ? DigLiftChoice.GoDeeper : DigLiftChoice.ClockOut;
            int index = Math.Max(0, rows.IndexOf(want));
            var row = DigLiftPanel.Row(level, index).Center.ToVector2();
            input.MousePosition = Vector2.Lerp(input.MousePosition, row, 0.2f); // glide onto the row (hover selects it)
            if (time < _nextPanelAct) return;
            input.Click(row);
            _nextPanelAct = time + 1.4f;
            if (want == DigLiftChoice.RefillFuel) _refilled = true;
            else if (want == DigLiftChoice.Heal) _healed = true;
            else if (want == DigLiftChoice.GoDeeper) _deepersTaken++;
        }

        /// <summary>Cheapest dig-path on a 4-cell grid from the bot to the lift (Dijkstra; air 1, rock up to 9, bedrock/magma never).</summary>
        private void Plan(DigWorldComponent map, Vector2 from, Vector2 to)
        {
            _path.Clear();
            int gw = map.Width / PathCell, gh = map.Height / PathCell;
            int Node(Vector2 p) => Math.Clamp((int)p.Y / PathCell, 0, gh - 1) * gw + Math.Clamp((int)p.X / PathCell, 0, gw - 1);
            int start = Node(from), goal = Node(to);
            var cost = new float[gw * gh];
            var prev = new int[gw * gh];
            Array.Fill(cost, float.MaxValue);
            var open = new PriorityQueue<int, float>();
            cost[start] = 0f;
            open.Enqueue(start, 0f);
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (open.TryDequeue(out int n, out float c))
            {
                if (c > cost[n]) continue;
                if (n == goal) break;
                int x = n % gw, y = n / gw;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + dx[k], ny = y + dy[k];
                    if (nx < 1 || ny < 1 || nx >= gw - 2 || ny >= gh - 3) continue;
                    float step = StepCost(map, nx * PathCell, ny * PathCell);
                    if (step < 0f) continue;
                    if (dy[k] < 0) step += 1.5f; // climbing is slow
                    int m = ny * gw + nx;
                    float nc = c + step;
                    if (nc >= cost[m]) continue;
                    cost[m] = nc;
                    prev[m] = n;
                    open.Enqueue(m, nc);
                }
            }
            if (cost[goal] == float.MaxValue) return;
            for (int n = goal; n != start; n = prev[n])
                _path.Add(new Vector2((n % gw) * PathCell + PathCell / 2f, (n / gw) * PathCell + PathCell / 2f));
            _path.Reverse();
        }

        /// <summary>Body-sized box (8x12) at a node: -1 if bedrock or magma is in it, else 1 + 8 x the share of rock (tunnels usually win).</summary>
        private static float StepCost(DigWorldComponent map, int x, int y)
        {
            int solid = 0, total = 0;
            for (int yy = y - 8; yy <= y + 3; yy++)
                for (int xx = x - 3; xx <= x + 4; xx++)
                {
                    var cell = DigWorldUtils.GetCell(map, xx, yy);
                    if (cell == DigCellType.Bedrock || cell == DigCellType.Magma) return -1f;
                    if (cell != DigCellType.Empty) solid++;
                    total++;
                }
            return 1f + 8f * solid / Math.Max(1, total);
        }
    }
}
