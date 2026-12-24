using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Playtest
{
    /// <summary>
    /// Footage bot brain for normal levels: solves the level once with <see cref="PipLevelSolver"/> (recording every move),
    /// then plays it through <see cref="PipContext.Drive"/> with the same <see cref="PipMacroRunner"/> the solver used:
    /// break the walls each pass needs, collect the sunstones, leave by the gate (or the secret gate). Before each move it
    /// nudges Pip onto the solver's start pixel (a few pixels at most), so the replay matches; anything that goes wrong
    /// (an enemy, a moving platform) just means a new plan from wherever Pip lands. Footage and smoke only.
    /// </summary>
    public sealed class PipRouteDriver
    {
        private readonly PipContext _ctx;
        private readonly PipScenario _scenario;
        private PipLevelDef _def;
        private PipRouteGraph _graph;
        private Dictionary<(int, int, int), List<PipRouteGraph.Edge>> _out;
        private Dictionary<(int, int, int), List<PipRouteGraph.Action>> _actions;
        private int _pass;
        private PipMacroRunner _runner;
        private bool _runnerStarted;
        private int _catchesSeen;
        private int _throwFrames = -1, _throwDir;
        private int _idleFrames, _waitFrames, _lostCount;
        private bool _skipStones;
        private PipRouteGraph.Edge? _current;
        private int _deathsAtStart;
        private readonly Dictionary<((int, int, int), PipMacro), int> _fails = new Dictionary<((int, int, int), PipMacro), int>();
        public string LastPlan = "";

        public PipRouteDriver(PipContext ctx, PipScenario scenario)
        {
            _ctx = ctx;
            _scenario = scenario ?? new PipScenario();
        }

        public PipContext Context => _ctx;

        public bool Ready(PipLevelDef def) => _def == def && _graph != null;

        /// <summary>Solve the level (blocking; autoplay runs in fixed steps so no game time passes).</summary>
        public void Prepare(PipLevelDef def)
        {
            if (_def == def) return;
            _def = def;
            var result = PipLevelSolver.Solve(def, PipMoveSet.All, record: true);
            _graph = result.Graph;
            _out = new Dictionary<(int, int, int), List<PipRouteGraph.Edge>>();
            foreach (var e in _graph.Edges)
            {
                if (!_out.TryGetValue(e.From, out var list)) _out[e.From] = list = new List<PipRouteGraph.Edge>();
                list.Add(e);
            }
            _actions = new Dictionary<(int, int, int), List<PipRouteGraph.Action>>();
            foreach (var a in _graph.Actions)
            {
                if (!_actions.TryGetValue(a.Node, out var list)) _actions[a.Node] = list = new List<PipRouteGraph.Action>();
                list.Add(a);
            }
            _pass = 0;
            _runner = null;
            _throwFrames = -1;
            Console.WriteLine($"[pip-bot] route plan {result} edges {_graph.Edges.Count} actions {_graph.Actions.Count}");
        }

        public bool Drive(World world, Entity hero, ref SideScrollerIntentComponent intent, ref SideMoveIntentComponent moves, ref CompanionIntentComponent mote)
        {
            var level = _ctx.Level;
            if (level == null || _graph == null || level.Def != _def) return false;
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            var h = world.GetComponent<PipHeroComponent>(hero);
            intent = new SideScrollerIntentComponent();
            moves.DashPressed = moves.SlamPressed = false;
            var moveState = world.TryGetComponent<SideMoveStateComponent>(hero, out var ms) ? ms : default;
            mote = new CompanionIntentComponent();

            if (h.HurtFlash > 0.5f && _runner != null) { _runner = null; NoteFail(); } // knocked back: plan again on landing
            if (level.Deaths != _deathsAtStart && _current.HasValue) { NoteFail(); _runner = null; }

            // A move in progress: finish the previous frame, then this frame's buttons.
            if (_runner != null)
            {
                if (_runnerStarted)
                {
                    if (_ctx.StatCatches != _catchesSeen) { _catchesSeen = _ctx.StatCatches; _runner.NoteCatch(); }
                    if (_runner.After(body, moveState) || _runner.TimedOut) { _runner = null; CheckLanding(body, level); }
                }
                if (_runner != null)
                {
                    _runnerStarted = true;
                    _runner.Input(body, moveState, ref moves, out intent, out bool throwHeld, out var aim);
                    mote = new CompanionIntentComponent { ThrowHeld = throwHeld, Aim = aim };
                    return true;
                }
            }

            // A Mote throw in progress: aim, hold, let go, wait for Mote.
            if (_throwFrames >= 0)
            {
                _throwFrames++;
                float a = _throwDir * MathF.PI / 4f;
                var aimDir = new Vector2(MathF.Round(MathF.Cos(a)), MathF.Round(MathF.Sin(a)));
                mote = new CompanionIntentComponent { ThrowHeld = _throwFrames <= 8, Aim = _throwFrames <= 9 ? aimDir : Vector2.Zero };
                bool back = PipWorld.TryMote(world, out _, out var m) && m.State == CompanionState.Following;
                if ((_throwFrames > 14 && back) || _throwFrames > 120) _throwFrames = -1;
                return true;
            }

            if (_waitFrames > 0) { _waitFrames--; return true; }
            if (Hunt(world, body, ref intent)) return true;
            if (!body.Grounded || moveState.Move != SideMove.None) return true;
            if (_huntCooldown <= 0 && StartHunt(world, body, ref intent)) return true;

            // Standing: where are we, what next?
            var node = ((int)(body.Center.X / 16), body.Bottom / 16 - 1, PipLevelSolver.StateOf(level.RedSolid, h.Power));
            AdvancePass(level);
            if (!_out.ContainsKey(node) && !_actions.ContainsKey(node))
            {
                foreach (int dx in new[] { -1, 1 })
                {
                    var n2 = (node.Item1 + dx, node.Item2, node.Item3);
                    if (_out.ContainsKey(n2) || _actions.ContainsKey(n2)) { node = n2; break; }
                }
            }
            bool secretFirst = _scenario.SecretExit && _graph.Edges.Any(x => x.Secret);
            var step = Plan(level, node, secretFirst) ?? Plan(level, node, !secretFirst);
            if (step == null)
            {
                if (_idleFrames == 0) Console.WriteLine($"[pip-bot] {level.Time:0.00}s lost at {node} pass {_pass}");
                if (_idleFrames == 0 && ++_lostCount > 4) _skipStones = true; // the stones left are out of reach from here
                // Lost: hop toward the start side and look again.
                if (++_idleFrames > 30) { _idleFrames = 0; StartRunner(world, hero, ref body, new PipMacro(PipMacroKind.Jump, body.Facing >= 0 ? -1 : 1, false, 40, 0), false); }
                return true;
            }
            _idleFrames = 0;
            var (edge, action) = step.Value;
            bool onMover = OnMover(world, body);
            if (edge.HasValue)
            {
                var e = edge.Value;
                // Moving platform: wait until one is about to be where the move lands.
                if (e.Lands && _graph.MoverTiles.Contains(new Point(e.To.X, e.To.Y)) && !StandableNow(level, e.To) && !MoverNear(world, e.To, e.Frames))
                {
                    _waitFrames = 2;
                    return true;
                }
                LastPlan = $"edge {e.From}->{e.To} {e.Macro}";
                Console.WriteLine($"[pip-bot] {level.Time:0.00}s at {body.Pixel} pass {_pass} {LastPlan}");
                StartRunner(world, hero, ref body, e.Macro, !onMover, e.From);
                _current = e;
                _deathsAtStart = level.Deaths;
                _runner.Input(body, moveState, ref moves, out intent, out bool th, out var aim0);
                _runnerStarted = true;
                mote = new CompanionIntentComponent { ThrowHeld = th, Aim = aim0 };
                return true;
            }
            var act = action.Value;
            LastPlan = $"action {act.Node} dir {act.Dir} breaks {(act.HasBreak ? act.Breaks.ToString() : "-")} stone {act.Stone}";
            Console.WriteLine($"[pip-bot] {level.Time:0.00}s at {body.Pixel} pass {_pass} {LastPlan}");
            Snap(world, hero, ref body, act.Node);
            if (act.Dir < 0)
            {
                StartRunner(world, hero, ref body, new PipMacro(PipMacroKind.Pound, 1, false, 40, 1, 18, 0), false);
                return true;
            }
            _throwDir = act.Dir;
            _throwFrames = 0;
            mote = new CompanionIntentComponent { ThrowHeld = true, Aim = Vector2.Zero };
            return true;
        }

        // ------------------------------------------------------------------ stomps (footage: the bot used to walk past every enemy)

        private Entity _huntTarget;
        private int _huntFrames = -1, _huntCooldown;

        /// <summary>
        /// Standing, with a stompable enemy on the same floor 16-120 px away and nothing solid in between: jump at it.
        /// The route plan simply starts again from wherever Pip lands.
        /// </summary>
        private bool StartHunt(World world, in SideScrollerBodyComponent body, ref SideScrollerIntentComponent intent)
        {
            var level = _ctx.Level;
            var grid = level.Map.Grid();
            foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>().ToList())
            {
                if (world.HasComponent<PipBossComponent>(e)) continue;
                var enemy = world.GetComponent<PipEnemyComponent>(e);
                if (enemy.Health <= 0 || (PipEnemies.Info(enemy.Kind).Spiked && enemy.Flipped <= 0f)) continue;
                var eb = world.GetComponent<SideScrollerBodyComponent>(e);
                if (!eb.Grounded || Math.Abs(eb.Bottom - body.Bottom) > 6) continue;
                float dx = eb.Center.X - body.Center.X;
                if (Math.Abs(dx) < 16f || Math.Abs(dx) > 120f) continue;
                bool blocked = false;
                int y = body.Pixel.Y + body.Box.Height / 2;
                for (int x = (int)Math.Min(body.Center.X, eb.Center.X); x <= (int)Math.Max(body.Center.X, eb.Center.X) && !blocked; x += 4)
                    if (grid.IsSolid(x, y) || grid.IsSolid(x, y - 20)) blocked = true;
                if (blocked) continue;
                _huntTarget = e;
                _huntFrames = 0;
                _runner = null;
                _current = null;
                intent.JumpPressed = true;
                intent.JumpHeld = true;
                intent.MoveX = Math.Sign(dx);
                Console.WriteLine($"[pip-bot] {level.Time:0.00}s stomp hunt {enemy.Kind} dx {dx:0}");
                return true;
            }
            return false;
        }

        /// <summary>In the air after <see cref="StartHunt"/>: steer over the enemy and come down on it.</summary>
        private bool Hunt(World world, in SideScrollerBodyComponent body, ref SideScrollerIntentComponent intent)
        {
            if (_huntCooldown > 0) _huntCooldown--;
            if (_huntFrames < 0) return false;
            _huntFrames++;
            bool alive = world.HasComponent<PipEnemyComponent>(_huntTarget) && world.HasComponent<SideScrollerBodyComponent>(_huntTarget);
            if ((body.Grounded && _huntFrames > 3) || _huntFrames > 90)
            {
                Console.WriteLine($"[pip-bot] stomp hunt {(alive && world.GetComponent<PipEnemyComponent>(_huntTarget).Health > 0 ? "missed" : "hit")}");
                _huntFrames = -1;
                _huntCooldown = 45;
                return false;
            }
            intent.JumpHeld = _huntFrames < 14;
            if (alive)
            {
                var eb = world.GetComponent<SideScrollerBodyComponent>(_huntTarget);
                float dx = eb.Center.X - body.Center.X;
                intent.MoveX = Math.Abs(dx) > 3f ? Math.Sign(dx) : 0f;
            }
            return true;
        }

        private void CheckLanding(in SideScrollerBodyComponent body, PipLevelState level)
        {
            if (!_current.HasValue) return;
            var e = _current.Value;
            var at = ((int)(body.Center.X / 16), body.Bottom / 16 - 1);
            if (e.Lands && (Math.Abs(at.Item1 - e.To.X) > 1 || at.Item2 != e.To.Y)) NoteFail();
            _current = null;
        }

        /// <summary>A move that went wrong twice is not used again this level.</summary>
        private void NoteFail()
        {
            if (!_current.HasValue) return;
            var key = (_current.Value.From, _current.Value.Macro);
            _fails[key] = _fails.TryGetValue(key, out int n) ? n + 1 : 1;
            Console.WriteLine($"[pip-bot] move failed ({_fails[key]}x): {_current.Value.From}->{_current.Value.To} {_current.Value.Macro}");
            _current = null;
        }

        private void StartRunner(World world, Entity hero, ref SideScrollerBodyComponent body, PipMacro m, bool snap, (int, int, int)? from = null)
        {
            if (snap && from.HasValue) Snap(world, hero, ref body, from.Value);
            body.Facing = m.Dir;
            if (m.RunStart) body.Velocity.X = m.Dir * PipTuning.Hero.RunSpeed;
            world.AddComponent(hero, body);
            _runner = new PipMacroRunner(m, body);
            _runnerStarted = false;
            _catchesSeen = _ctx.StatCatches;
        }

        private static void Snap(World world, Entity hero, ref SideScrollerBodyComponent body, (int X, int Y, int State) node)
        {
            var p = PipRouteGraph.StandPixel(node.X, node.Y);
            if (Math.Abs(p.X - body.Pixel.X) > 18 || Math.Abs(p.Y - body.Pixel.Y) > 3) return;
            body.Pixel = p;
            body.Remainder = Vector2.Zero;
            body.Velocity = Vector2.Zero;
            world.AddComponent(hero, body);
        }

        private void AdvancePass(PipLevelState level)
        {
            while (_pass < _graph.Waves.Count && _graph.Waves[_pass].All(t => !Breakable(level.Layout.At(t.X, t.Y))))
                _pass++;
        }

        private (PipRouteGraph.Edge? Edge, PipRouteGraph.Action? Action)? Plan(PipLevelState level, (int, int, int) start, bool secretExit)
        {
            int pass = Math.Min(_pass, _graph.Passes - 1);
            bool breaking = _pass < _graph.Waves.Count;
            var wave = breaking ? new HashSet<Point>(_graph.Waves[_pass].Where(t => Breakable(level.Layout.At(t.X, t.Y)))) : null;
            int have = level.SunstonesNow;
            bool WantStone(int i) => !_skipStones && (have & (1 << i)) == 0 && (_scenario.Stones < 0 || _scenario.Stones == i + 1);
            bool wantAnyStone = !breaking && Enumerable.Range(0, 3).Any(WantStone) && _scenario.Stones != 0 && StonesReachable(pass, WantStone);

            bool ActionHits(PipRouteGraph.Action a) => a.Pass == pass && (breaking ? a.HasBreak && wave.Contains(a.Breaks) : wantAnyStone && a.Stone >= 0 && WantStone(a.Stone));
            bool EdgeHits(PipRouteGraph.Edge e) => e.Pass == pass && (breaking ? e.Breaks != null && e.Breaks.Any(wave.Contains) :
                (wantAnyStone ? e.Stones.Any(WantStone) : (secretExit ? e.Secret : e.Goal)));

            // Dijkstra over standing tiles (cost: walks cheap, fancy moves dearer).
            var dist = new Dictionary<(int, int, int), int> { [start] = 0 };
            var first = new Dictionary<(int, int, int), PipRouteGraph.Edge?> { [start] = null };
            var queue = new PriorityQueue<(int, int, int), int>();
            queue.Enqueue(start, 0);
            while (queue.TryDequeue(out var n, out int d))
            {
                if (d > dist[n]) continue;
                if (_actions.TryGetValue(n, out var acts))
                    foreach (var a in acts)
                        if (ActionHits(a)) return first[n].HasValue ? (first[n], null) : (null, a);
                if (!_out.TryGetValue(n, out var edges)) continue;
                foreach (var e in edges)
                {
                    if (e.Pass != pass) continue;
                    if (_fails.TryGetValue((e.From, e.Macro), out int failed) && failed >= 2) continue;
                    if (EdgeHits(e)) return (first[n] ?? e, null);
                    if (!e.Lands) continue;
                    int nd = d + Cost(e.Macro);
                    if (dist.TryGetValue(e.To, out int old) && old <= nd) continue;
                    dist[e.To] = nd;
                    first[e.To] = first[n] ?? e;
                    queue.Enqueue(e.To, nd);
                }
            }
            return null;
        }

        private static bool Breakable(PipTile t) => t is PipTile.Cracked or PipTile.Soil or PipTile.Nut or PipTile.Pod;

        private bool StonesReachable(int pass, Func<int, bool> want) =>
            _graph.Edges.Any(e => e.Pass == pass && e.Stones.Any(i => want(i))) || _graph.Actions.Any(a => a.Pass == pass && a.Stone >= 0 && want(a.Stone));

        private static int Cost(PipMacro m) => m.Kind switch
        {
            PipMacroKind.Walk => 2,
            PipMacroKind.Jump => m.RunStart ? 4 : 3,
            PipMacroKind.Drop => 3,
            PipMacroKind.Wall => 6,
            PipMacroKind.Catch => 9,
            _ => 5,
        };

        private static bool OnMover(World world, SideScrollerBodyComponent body)
        {
            foreach (var e in world.Query<MovingSolidComponent>())
            {
                var r = world.GetComponent<MovingSolidComponent>(e).Bounds;
                if (Math.Abs(body.Bottom - r.Top) <= 1 && body.Pixel.X + body.Box.Width > r.Left && body.Pixel.X < r.Right) return true;
            }
            return false;
        }

        /// <summary>Will a moving platform's deck be under <paramref name="tile"/> when a move of <paramref name="frames"/> lands?</summary>
        private static bool MoverNear(World world, (int X, int Y, int State) tile, int frames)
        {
            float tx = tile.X * 16 + 8, ty = (tile.Y + 1) * 16;
            foreach (var e in world.Query<MovingSolidComponent>())
            {
                var m = world.GetComponent<MovingSolidComponent>(e);
                if (!m.Active) continue;
                var p = m.PositionAt(m.Time + frames / 60f);
                if (tx >= p.X + 3 && tx <= p.X + m.Size.X - 3 && Math.Abs(p.Y - ty) < 8f) return true;
            }
            return false;
        }

        private static bool StandableNow(PipLevelState level, (int X, int Y, int State) tile) =>
            level.Map.Get(tile.X, tile.Y + 1) != ECS_Base.Mechanics.SideScroller.Data.TileCollision.Empty;
    }
}
