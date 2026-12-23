using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Companion.Systems;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Which moves the level solver may use. Basic = run, jump, wall jump, drop through, Mote throws from the ground.</summary>
    [Flags]
    public enum PipMoveSet { Basic = 0, Dive = 1, Pound = 2, Catch = 4, All = Dive | Pound | Catch }

    /// <summary>What a solver run reached.</summary>
    public sealed class PipSolveResult
    {
        public PipLevelDef Def;
        public PipMoveSet Moves;
        /// <summary>Sunstone indexes (0..2) reached.</summary>
        public readonly HashSet<int> Sunstones = new HashSet<int>();
        public bool Goal, Secret, Boss;
        public int Nodes, Passes;
        /// <summary>Standing tiles reached (last pass), for debugging and the level report.</summary>
        public readonly HashSet<Point> Reached = new HashSet<Point>();

        /// <summary>The level text with reached standing tiles marked '+' (debug view).</summary>
        public string Picture()
        {
            var rows = Def.Rows.Select(r => r.ToCharArray()).ToArray();
            foreach (var p in Reached) if (p.Y >= 0 && p.Y < rows.Length && p.X >= 0 && p.X < rows[p.Y].Length && rows[p.Y][p.X] == '.') rows[p.Y][p.X] = '+';
            return string.Join("\n", rows.Select(r => new string(r)));
        }
        public double Seconds;
        /// <summary>Every move found, per pass (only when solved with record: true): the route bot plans on it.</summary>
        public PipRouteGraph Graph;
        public override string ToString() =>
            $"{Def.Id} [{Moves}] stones {string.Join(",", Sunstones.OrderBy(i => i).Select(i => i + 1))} goal {Goal} secret {Secret} nodes {Nodes} passes {Passes} {Seconds:0.0}s";
    }

    /// <summary>Moves found by the solver: edges between standing tiles and actions from a standing tile, per pass.</summary>
    public sealed class PipRouteGraph
    {
        public struct Edge
        {
            public (int X, int Y, int State) From, To;
            /// <summary>False when the macro ended in a gate (no landing).</summary>
            public bool Lands;
            public PipMacro Macro;
            public int Pass;
            /// <summary>Frames the move took in the solver.</summary>
            public int Frames;
            public int[] Stones;
            public bool Goal, Secret;
        }

        public struct Action
        {
            public (int X, int Y, int State) Node;
            public int Pass;
            /// <summary>0..7 = Mote throw direction (45 degree steps from right, clockwise on screen); -1 = pound the floor.</summary>
            public int Dir;
            public int Stone;
            public Point Breaks;
            public bool HasBreak, Toggle;
        }

        public readonly List<Edge> Edges = new List<Edge>();
        public readonly List<Action> Actions = new List<Action>();
        /// <summary>Tiles broken after each pass (pass p's breaks open pass p+1's edges).</summary>
        public readonly List<List<Point>> Waves = new List<List<Point>>();
        public int Passes;
        public Point Start;
        /// <summary>Tiles that are only standable because a moving platform passes there.</summary>
        public readonly HashSet<Point> MoverTiles = new HashSet<Point>();

        /// <summary>Standing pixel for a tile (the solver's start point for every move).</summary>
        public static Point StandPixel(int tx, int ty) => new Point(tx * 16 + (16 - PipTuning.HeroWidth) / 2, (ty + 1) * 16 - PipTuning.HeroHeight);
    }

    /// <summary>
    /// Level reachability check that plays the level with the game's real motion code (<see cref="SideMoves"/>,
    /// <see cref="CompanionSystem"/>, <see cref="PipMoves"/>). From every reachable standing tile it tries a fixed set of
    /// input "macros" (walks, jumps of several heights and air control, drop-throughs, wall-jump climbs, dives with slides
    /// and slide hops, pounds and pound jumps, throw-dive-catch chains), records where each one lands and every sunstone /
    /// gate it touches. Mote throws from standing tiles (8 directions) break cracked rock, flip switches and grab sunstones;
    /// standing on soft soil with the pound allowed breaks it; broken blocks start another pass (fixpoint). Moving platforms
    /// count as one-way stepping stones along their path; constant updrafts push; timed gusts are ignored (wait for a lull);
    /// enemies are ignored; touching spikes or thorns or falling out discards a macro. Conservative: a "reachable" verdict is
    /// a real input sequence (from a tile-centered start); "unreachable" may still be possible with finer play.
    /// </summary>
    public static class PipLevelSolver
    {
        private const int TS = 16;
        private static readonly PixelHitbox Box = new PixelHitbox(PipTuning.HeroWidth, PipTuning.HeroHeight, 1, 1);

        private sealed class Level
        {
            public PipLevelDef Def;
            public PipLayout Layout;
            public TileCollisionMap[] Maps = new TileCollisionMap[2]; // [0] red solid, [1] blue solid
            public List<(int Index, Rectangle Box)> Stones = new List<(int, Rectangle)>();
            public List<(bool Secret, Rectangle Area)> Gates = new List<(bool, Rectangle)>();
            public List<Rectangle> Updrafts = new List<Rectangle>();
            public List<Vector2> UpdraftForce = new List<Vector2>();
            public Rectangle BossArea;
            public HashSet<Point> MoverTiles = new HashSet<Point>();
            public bool HasBoss;
        }

        /// <summary>Solves one level with the given moves.</summary>
        public static PipSolveResult Solve(PipLevelDef def, PipMoveSet moves, bool record = false)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var lv = Load(def);
            var result = new PipSolveResult { Def = def, Moves = moves };
            var graph = record ? new PipRouteGraph() : null;
            var edgeBag = record ? new ConcurrentBag<PipRouteGraph.Edge>() : null;
            if (record) { foreach (var p in lv.MoverTiles) graph.MoverTiles.Add(p); }
            var macros = Macros(moves);
            var start = lv.Layout.Spawns.First(s => s.Kind == PipSpawn.Start).Tile;
            var broken = new HashSet<Point>();
            var collected = new ConcurrentDictionary<int, bool>();
            bool goal = false, secret = false;
            for (int pass = 0; pass < 12; pass++)
            {
                result.Passes = pass + 1;
                var seen = new ConcurrentDictionary<(int, int, int), bool>();
                var breakable = new ConcurrentDictionary<Point, bool>();
                var frontier = new List<(int, int, int)> { (start.X, start.Y, 0) };
                seen[(start.X, start.Y, 0)] = true;
                int goalFlag = 0, secretFlag = 0;
                while (frontier.Count > 0)
                {
                    var next = new ConcurrentBag<(int, int, int)>();
                    void Reach((int, int, int) n) { if (seen.TryAdd(n, true)) next.Add(n); }
                    // Per node: Mote throws and pounds on soil; then every (node, macro) pair runs in parallel.
                    var room = new Dictionary<(int, int, int), (bool, bool)>();
                    foreach (var node in frontier)
                    {
                        var (tx, ty, st) = node;
                        var map = lv.Maps[st];
                        var pixel = RespawnFor(tx, ty);
                        int passNow = pass;
                        Throws(lv, map, pixel, st, collected, breakable, out bool toggles, !record ? null : (d, stone, crack, toggle) =>
                            graph.Actions.Add(new PipRouteGraph.Action { Node = node, Pass = passNow, Dir = d, Stone = stone, Breaks = crack ?? default, HasBreak = crack.HasValue, Toggle = toggle }));
                        if (toggles) Reach((tx, ty, 1 - st));
                        if ((moves & PipMoveSet.Pound) != 0)
                            for (int x = (pixel.X + 1) / TS; x <= (pixel.X + Box.Width - 2) / TS; x++)
                                if (lv.Layout.At(x, ty + 1) == PipTile.Soil)
                                {
                                    breakable[new Point(x, ty + 1)] = true;
                                    if (record) graph.Actions.Add(new PipRouteGraph.Action { Node = node, Pass = pass, Dir = -1, Stone = -1, Breaks = new Point(x, ty + 1), HasBreak = true });
                                }
                        room[node] = (Standable(map, tx - 1, ty), Standable(map, tx + 1, ty));
                    }
                    var work = new List<((int, int, int) Node, PipMacro M)>();
                    foreach (var node in frontier)
                    {
                        var (roomLeft, roomRight) = room[node];
                        foreach (var m in macros)
                            if (!m.RunStart || (m.Dir > 0 ? roomLeft : roomRight)) work.Add((node, m));
                    }
                    int passIndex = pass;
                    Parallel.ForEach(work, item =>
                    {
                        var (tx, ty, st) = item.Node;
                        bool ok = Run(lv, item.M, RespawnFor(tx, ty), st, out var land, out int landState, collected, ref goalFlag, ref secretFlag,
                            out var edgeStones, out bool edgeGoal, out bool edgeSecret, out int frames);
                        if (ok) Reach((land.X, land.Y, landState));
                        if (record && (ok || edgeGoal || edgeSecret))
                            edgeBag.Add(new PipRouteGraph.Edge
                            {
                                From = item.Node, To = (land.X, land.Y, landState), Lands = ok, Macro = item.M, Pass = passIndex, Frames = frames,
                                Stones = edgeStones?.Distinct().ToArray() ?? Array.Empty<int>(), Goal = edgeGoal, Secret = edgeSecret,
                            });
                    });
                    frontier = next.ToList();
                }
                goal |= goalFlag != 0;
                secret |= secretFlag != 0;
                result.Nodes = seen.Count;
                result.Reached.Clear();
                foreach (var (x, y, _) in seen.Keys) result.Reached.Add(new Point(x, y));
                var fresh = breakable.Keys.Where(p => !broken.Contains(p)).ToList();
                if (fresh.Count == 0) break;
                var before = new HashSet<Point>(broken);
                foreach (var p in fresh) Break(lv, p, broken);
                if (record) graph.Waves.Add(broken.Where(p => !before.Contains(p)).ToList());
            }
            foreach (var k in collected.Keys) result.Sunstones.Add(k);
            result.Goal = goal;
            result.Secret = secret;
            result.Seconds = clock.Elapsed.TotalSeconds;
            if (record)
            {
                graph.Edges.AddRange(edgeBag);
                graph.Passes = result.Passes;
                graph.Start = start;
                result.Graph = graph;
            }
            return result;
        }

        private static Level Load(PipLevelDef def)
        {
            var lv = new Level { Def = def, Layout = PipLegend.Parse(def.Rows) };
            lv.Maps[0] = PipLegend.BuildCollision(lv.Layout, true);
            lv.Maps[1] = PipLegend.BuildCollision(lv.Layout, false);
            // Moving platforms: one-way stepping stones along the path (riding one is always possible).
            foreach (var mv in def.Movers)
            {
                var from = new Vector2(mv.From.X, mv.From.Y);
                var to = new Vector2(mv.To.X, mv.To.Y);
                int steps = Math.Max(1, (int)Math.Ceiling(Vector2.Distance(from, to) / 1.5f));
                for (int i = 0; i <= steps; i++)
                {
                    var p = Vector2.Lerp(from, to, i / (float)steps);
                    int y = (int)Math.Round(p.Y);
                    for (int k = 0; k < mv.Width; k++)
                    {
                        int x = (int)Math.Round(p.X) + k;
                        if (lv.Maps[0].Get(x, y) == TileCollision.Empty) lv.MoverTiles.Add(new Point(x, y - 1));
                        foreach (var map in lv.Maps) if (map.Get(x, y) == TileCollision.Empty) map.Set(x, y, TileCollision.OneWay);
                    }
                }
            }
            foreach (var w in def.Winds)
            {
                if (w.Period > 0f) continue;
                lv.Updrafts.Add(new Rectangle(w.Tiles.X * TS, w.Tiles.Y * TS, w.Tiles.Width * TS, w.Tiles.Height * TS));
                lv.UpdraftForce.Add(w.Push);
            }
            foreach (var s in lv.Layout.Spawns)
            {
                var c = new Point(s.Tile.X * TS + TS / 2, s.Tile.Y * TS + TS / 2);
                switch (s.Kind)
                {
                    case PipSpawn.Sunstone: lv.Stones.Add((s.Index, new Rectangle(c.X - 7, c.Y - 7, 14, 14))); break;
                    case PipSpawn.Goal: lv.Gates.Add((false, new Rectangle(s.Tile.X * TS + 2, (s.Tile.Y - 2) * TS, 12, 48))); break;
                    case PipSpawn.SecretGoal: lv.Gates.Add((true, new Rectangle(s.Tile.X * TS + 2, (s.Tile.Y - 2) * TS, 12, 48))); break;
                    case PipSpawn.Boss: lv.HasBoss = true; break;
                }
            }
            return lv;
        }

        private static Point RespawnFor(int tx, int ty) => new Point(tx * TS + (TS - PipTuning.HeroWidth) / 2, (ty + 1) * TS - PipTuning.HeroHeight);

        private static bool Standable(TileCollisionMap map, int tx, int ty)
        {
            var p = RespawnFor(tx, ty);
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            if (PixelMover.Overlaps(walls, p, Box)) return false;
            var floor = new SideScrollerGrid(map, p.Y + Box.Height - 1, false);
            return PixelMover.IsGrounded(floor, p, Box);
        }

        private static void Break(Level lv, Point start, HashSet<Point> broken)
        {
            var kind = lv.Layout.At(start.X, start.Y);
            if (kind != PipTile.Cracked && kind != PipTile.Soil) return;
            var stack = new Stack<Point>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                if (lv.Layout.At(p.X, p.Y) != kind) continue;
                lv.Layout.Set(p.X, p.Y, PipTile.Empty);
                foreach (var map in lv.Maps) map.Set(p.X, p.Y, TileCollision.Empty);
                broken.Add(p);
                stack.Push(new Point(p.X + 1, p.Y)); stack.Push(new Point(p.X - 1, p.Y));
                stack.Push(new Point(p.X, p.Y + 1)); stack.Push(new Point(p.X, p.Y - 1));
            }
        }

        /// <summary>Eight Mote throws from a standing spot: first solid tile hit (cracked / switch) and sunstones on the way.</summary>
        private static void Throws(Level lv, TileCollisionMap map, Point pixel, int state, ConcurrentDictionary<int, bool> collected,
            ConcurrentDictionary<Point, bool> breakable, out bool toggles, Action<int, int, Point?, bool> note = null)
        {
            toggles = false;
            var anchor = new Vector2(pixel.X + Box.Width / 2f, pixel.Y + Box.Height / 2f - 3f);
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            for (int d = 0; d < 8; d++)
            {
                float a = d * MathF.PI / 4f;
                var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                // Same steps as CompanionSystem: one throw-speed step per frame, stop before the first solid point.
                var pos = anchor;
                float travelled = 0f, step = PipTuning.MoteThrowSpeed / 60f;
                while (travelled < PipTuning.MoteRange)
                {
                    foreach (var (index, box) in lv.Stones)
                        if (Vector2.Distance(pos, box.Center.ToVector2()) <= 11f && collected.TryAdd(index, true) | note != null) note?.Invoke(d, index, null, false);
                    var next = pos + dir * step;
                    if (!walls.IsSolid((int)MathF.Floor(next.X), (int)MathF.Floor(next.Y))) { pos = next; travelled += step; continue; }
                    var tile = PipMoves.HitTile(pos, dir, (x, y) => walls.IsSolid(x, y));
                    var t = lv.Layout.At(tile.X, tile.Y);
                    if (t == PipTile.Cracked) { breakable[tile] = true; note?.Invoke(d, -1, tile, false); }
                    else if (t == PipTile.Switch) { toggles = true; note?.Invoke(d, -1, null, true); }
                    break;
                }
            }
        }

        private static List<PipMacro> Macros(PipMoveSet set)
        {
            var list = new List<PipMacro>();
            foreach (int dir in new[] { 1, -1 })
            {
                list.Add(new PipMacro(PipMacroKind.Walk, dir, false));
                list.Add(new PipMacro(PipMacroKind.Drop, dir, false, mode: 0));
                list.Add(new PipMacro(PipMacroKind.Drop, dir, false, mode: 1));
                foreach (bool run in new[] { false, true })
                {
                    foreach (int hold in new[] { 3, 10, 40 })
                        foreach (int mode in new[] { 0, 1, 2, 3 })
                        {
                            if (mode == 3 && (dir < 0 || run)) continue; // straight up once
                            list.Add(new PipMacro(PipMacroKind.Jump, dir, run, hold, mode));
                        }
                    if ((set & PipMoveSet.Dive) != 0)
                        foreach (int at in new[] { 6, 14, 24 })
                            foreach (int hop in new[] { 0, 1 })
                                list.Add(new PipMacro(PipMacroKind.Dive, dir, run, 40, hop, at));
                }
                list.Add(new PipMacro(PipMacroKind.Wall, dir, false, mode: 0));
                list.Add(new PipMacro(PipMacroKind.Wall, dir, false, mode: 1));
                list.Add(new PipMacro(PipMacroKind.Wall, dir, true, mode: 0));
                if ((set & PipMoveSet.Dive) != 0)
                {
                    list.Add(new PipMacro(PipMacroKind.Dive, dir, false, 8, 0, 4));
                    list.Add(new PipMacro(PipMacroKind.Dive, dir, false, 8, 1, 4));
                    foreach (int hop in new[] { 0, 6, 14 }) list.Add(new PipMacro(PipMacroKind.Slide, dir, true, a: hop));
                    list.Add(new PipMacro(PipMacroKind.WalkDive, dir, true));
                    list.Add(new PipMacro(PipMacroKind.WallDive, dir, false));
                }
                if ((set & PipMoveSet.Pound) != 0)
                    foreach (int at in new[] { 18 })
                        foreach (int mode in new[] { 0, 1 })
                            foreach (int after in new[] { 0, 1, 2, 3 })
                                list.Add(new PipMacro(PipMacroKind.Pound, dir, false, 40, mode, at, after));
                if ((set & PipMoveSet.Catch) != 0)
                    foreach (int aim in new[] { 0, 1 })
                        foreach (int gap in new[] { 4, 14 })
                            foreach (int after in new[] { 0, 1, 2 })
                                list.Add(new PipMacro(PipMacroKind.Catch, dir, true, 40, aim, gap, after));
            }
            return list;
        }

        /// <summary>Plays one macro from a standing spot. True with the landing tile if it ends standing somewhere.</summary>
        private static bool Run(Level lv, in PipMacro m, Point start, int state, out Point land, out int landState,
            ConcurrentDictionary<int, bool> collected, ref int goal, ref int secret, out List<int> edgeStones, out bool edgeGoal, out bool edgeSecret, out int frames)
        {
            frames = 0;
            land = default;
            landState = state;
            edgeStones = null;
            edgeGoal = edgeSecret = false;
            var t = PipTuning.Hero;
            var set = PipTuning.MoveSet;
            var body = new SideScrollerBodyComponent(start, Box) { Grounded = true, WasGrounded = true, Facing = m.Dir };
            if (m.RunStart) body.Velocity.X = m.Dir * t.RunSpeed;
            var moves = new SideMoveIntentComponent();
            var moveState = new SideMoveStateComponent();
            var stamina = new StaminaComponent(1, float.MaxValue / 4f, 0f);
            var mote = new CompanionComponent(body.Center, PipTuning.MoteRange, PipTuning.MoteThrowSpeed, PipTuning.MoteReturnSpeed, new Vector2(-12, -12));
            var map = lv.Maps[state];
            var runner = new PipMacroRunner(m, body);
            var hitStones = new List<int>();
            bool hitGoal = false, hitSecret = false;
            bool finished = false;
            while (!runner.TimedOut)
            {
                runner.Input(body, moveState, ref moves, out var intent, out bool throwHeld, out var aim);

                // Wind: constant updrafts / currents.
                for (int i = 0; i < lv.Updrafts.Count; i++)
                    if (lv.Updrafts[i].Contains(body.Center.ToPoint())) body.ExternalAcceleration += lv.UpdraftForce[i];

                SideMoves.Step(ref body, intent, moves, t, ref moveState, set, ref stamina, map, null, 1f / 60f);

                if (m.Kind == PipMacroKind.Catch)
                {
                    mote.OwnerAnchor = body.Center + new Vector2(0f, -3f);
                    mote.OwnerFacing = body.Facing;
                    var grid = new SideScrollerGrid(map, int.MaxValue, true);
                    CompanionSystem.Step(ref mote, new CompanionIntentComponent { ThrowHeld = throwHeld, Aim = aim }, 1f / 60f,
                        p => grid.IsSolid((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y)));
                    if (PipMoves.TryCatch(ref body, ref moveState, ref mote, set.Dash.Value)) runner.NoteCatch();
                }

                // Head bump on a switch flips the colors (the same tiles PipHeroSystem tries).
                if (body.Has(SideScrollerEvents.HitHead))
                {
                    int y = (body.Pixel.Y - 1) / TS;
                    foreach (int tx in new[] { (int)(body.Center.X / TS), body.Pixel.X / TS, (body.Pixel.X + Box.Width - 1) / TS })
                    {
                        var tile = lv.Layout.At(tx, y);
                        if (tile == PipTile.Switch) { landState = 1 - landState; map = lv.Maps[landState]; break; }
                        if (tile == PipTile.Prize || tile == PipTile.PrizeCoat) break;
                    }
                }
                // Pound onto a switch flips it too.
                if (moveState.Happened(SideMoveEvents.SlamLand))
                    for (int x = (body.Pixel.X + 1) / TS; x <= (body.Pixel.X + Box.Width - 2) / TS; x++)
                        if (lv.Layout.At(x, body.Bottom / TS) == PipTile.Switch) { landState = 1 - landState; map = lv.Maps[landState]; break; }

                var bounds = body.Bounds;
                if (TouchesHazard(lv.Layout, bounds) || body.Pixel.Y > map.PixelHeight + 8) return false;
                var pick = bounds;
                pick.Inflate(2, 2);
                foreach (var (index, box) in lv.Stones) if (box.Intersects(pick)) hitStones.Add(index);
                foreach (var (sec, area) in lv.Gates) if (bounds.Intersects(area)) { if (sec) hitSecret = true; else hitGoal = true; }
                // The gate ends the level at once in the game.
                if (hitGoal || hitSecret) { finished = true; break; }
                // Moving platforms are short decks, not the long trail the solver draws: a slide would run off the end, and
                // a landing is where the move ends (the deck carries Pip on).
                if (body.Grounded && runner.Frame >= 2 && lv.MoverTiles.Contains(new Point((int)(body.Center.X / TS), body.Bottom / TS - 1)))
                {
                    if (moveState.Move != SideMove.None) return false;
                    if (!body.WasGrounded) { finished = true; break; }
                }
                if (runner.After(body, moveState)) { finished = true; break; }
            }
            frames = runner.Frame;
            if (!finished) { Commit(hitStones, false, false, collected, ref goal, ref secret, false); return false; }
            edgeStones = hitStones;
            edgeGoal = hitGoal;
            edgeSecret = hitSecret;
            Commit(hitStones, hitGoal, hitSecret, collected, ref goal, ref secret, true);
            if (hitGoal || hitSecret) return false;
            if (!body.Grounded) return false;
            land = new Point((int)(body.Center.X / TS), body.Bottom / TS - 1);
            if (!Standable(map, land.X, land.Y)) return false;
            return true;
        }

        private static bool Commit(List<int> stones, bool hitGoal, bool hitSecret, ConcurrentDictionary<int, bool> collected, ref int goal, ref int secret, bool ok)
        {
            foreach (int s in stones) collected[s] = true;
            if (hitGoal) System.Threading.Interlocked.Exchange(ref goal, 1);
            if (hitSecret) System.Threading.Interlocked.Exchange(ref secret, 1);
            return false;
        }

        /// <summary>Same hazard rule as <see cref="PipHeroSystem.TouchesHazard"/>.</summary>
        private static bool TouchesHazard(PipLayout layout, Rectangle b)
        {
            int x0 = (b.Left - 1) / TS, x1 = b.Right / TS, y0 = (b.Top - 1) / TS, y1 = b.Bottom / TS;
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    var t = layout.At(tx, ty);
                    if (t == PipTile.Spikes && b.Intersects(new Rectangle(tx * TS + 2, ty * TS + 9, 12, 7))) return true;
                    if (t == PipTile.Thorns && b.Intersects(new Rectangle(tx * TS - 1, ty * TS - 1, 18, 18))) return true;
                }
            return false;
        }
    }
}
