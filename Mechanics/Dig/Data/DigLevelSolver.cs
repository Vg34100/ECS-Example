using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Proves a level can be finished with the pickaxe alone: the player's body (6x10) can travel from the spawn to
    /// the lift without ever overlapping bedrock or magma (every other cell is pickaxe-diggable, so dirt and stone
    /// in the way only cost time). Breadth-first search on a 2-cell lattice, O(1) box tests from a prefix sum.
    /// Ignores gravity on purpose: going up is digging stairs, which the pickaxe can always do.
    /// </summary>
    public static class DigLevelSolver
    {
        public const int BodyWidth = 6;
        public const int BodyHeight = 10;
        private const int Step = 2;

        public static bool IsBlocking(byte cell) => cell == (byte)DigCellType.Bedrock || cell == (byte)DigCellType.Magma;

        public static bool RouteIsPassable(DigLevelResult level) =>
            CanReach(level.Cells, level.Width, level.Height, level.Spawn, level.Lift + new Vector2(0, -6), 10f);

        /// <summary>True if a body centred near <paramref name="from"/> can reach within <paramref name="reach"/> of
        /// <paramref name="to"/> without touching an uncuttable cell.</summary>
        public static bool CanReach(byte[] cells, int width, int height, Vector2 from, Vector2 to, float reach)
        {
            var sum = new int[(width + 1) * (height + 1)];
            for (int y = 0; y < height; y++)
            {
                int row = 0;
                for (int x = 0; x < width; x++)
                {
                    row += IsBlocking(cells[y * width + x]) ? 1 : 0;
                    sum[(y + 1) * (width + 1) + x + 1] = sum[y * (width + 1) + x + 1] + row;
                }
            }
            bool Free(int x, int y)
            {
                if (x < 0 || y < 0 || x + BodyWidth > width || y + BodyHeight > height) return false;
                int x1 = x + BodyWidth, y1 = y + BodyHeight, s = width + 1;
                return sum[y1 * s + x1] - sum[y * s + x1] - sum[y1 * s + x] + sum[y * s + x] == 0;
            }

            int nw = width / Step, nh = height / Step;
            var seen = new bool[nw * nh];
            var queue = new Queue<int>();
            // Start: the free lattice node nearest the spawn (the body may start a few cells off).
            int sx = (int)(from.X - BodyWidth / 2f) / Step, sy = (int)(from.Y - BodyHeight / 2f) / Step;
            bool started = false;
            for (int r = 0; r <= 6 && !started; r++)
                for (int dy = -r; dy <= r && !started; dy++)
                    for (int dx = -r; dx <= r && !started; dx++)
                    {
                        int nx = sx + dx, ny = sy + dy;
                        if (nx < 0 || ny < 0 || nx >= nw || ny >= nh || !Free(nx * Step, ny * Step)) continue;
                        seen[ny * nw + nx] = true;
                        queue.Enqueue(ny * nw + nx);
                        started = true;
                    }
            if (!started) return false;

            float reachSq = reach * reach;
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                int x = n % nw, y = n / nw;
                var centre = new Vector2(x * Step + BodyWidth / 2f, y * Step + BodyHeight / 2f);
                if (Vector2.DistanceSquared(centre, to) <= reachSq) return true;
                Visit(x + 1, y); Visit(x - 1, y); Visit(x, y + 1); Visit(x, y - 1);
            }
            return false;

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= nw || y >= nh) return;
                int i = y * nw + x;
                if (seen[i] || !Free(x * Step, y * Step)) return;
                seen[i] = true;
                queue.Enqueue(i);
            }
        }

        /// <summary>Every lattice node a body can reach from <paramref name="from"/> without touching bedrock or magma (one
        /// flood, then O(1) questions: used to place ore pockets that the pickaxe can always get to).</summary>
        public sealed class ReachMap
        {
            internal bool[] Seen;
            internal int Nw, Nh;

            /// <summary>True if a reached body centre lies within <paramref name="reach"/> of <paramref name="to"/>.</summary>
            public bool CanReach(Vector2 to, float reach)
            {
                if (Seen == null) return false;
                int r = (int)MathF.Ceiling(reach / Step) + 1;
                int cx = (int)((to.X - BodyWidth / 2f) / Step), cy = (int)((to.Y - BodyHeight / 2f) / Step);
                float reachSq = reach * reach;
                for (int y = Math.Max(0, cy - r); y <= Math.Min(Nh - 1, cy + r); y++)
                    for (int x = Math.Max(0, cx - r); x <= Math.Min(Nw - 1, cx + r); x++)
                    {
                        if (!Seen[y * Nw + x]) continue;
                        var centre = new Vector2(x * Step + BodyWidth / 2f, y * Step + BodyHeight / 2f);
                        if (Vector2.DistanceSquared(centre, to) <= reachSq) return true;
                    }
                return false;
            }
        }

        public static ReachMap Flood(byte[] cells, int width, int height, Vector2 from)
        {
            var map = new ReachMap { Nw = width / Step, Nh = height / Step };
            map.Seen = new bool[map.Nw * map.Nh];
                        FloodInto(cells, width, height, from, map.Seen);
            return map;
        }

        private static void FloodInto(byte[] cells, int width, int height, Vector2 from, bool[] seen)
        {
            var sum = new int[(width + 1) * (height + 1)];
            for (int y = 0; y < height; y++)
            {
                int row = 0;
                for (int x = 0; x < width; x++)
                {
                    row += IsBlocking(cells[y * width + x]) ? 1 : 0;
                    sum[(y + 1) * (width + 1) + x + 1] = sum[y * (width + 1) + x + 1] + row;
                }
            }
            bool Free(int x, int y)
            {
                if (x < 0 || y < 0 || x + BodyWidth > width || y + BodyHeight > height) return false;
                int x1 = x + BodyWidth, y1 = y + BodyHeight, s = width + 1;
                return sum[y1 * s + x1] - sum[y * s + x1] - sum[y1 * s + x] + sum[y * s + x] == 0;
            }
            int nw = width / Step, nh = height / Step;
            var queue = new Queue<int>();
            int sx = (int)(from.X - BodyWidth / 2f) / Step, sy = (int)(from.Y - BodyHeight / 2f) / Step;
            bool started = false;
            for (int r = 0; r <= 6 && !started; r++)
                for (int dy = -r; dy <= r && !started; dy++)
                    for (int dx = -r; dx <= r && !started; dx++)
                    {
                        int nx = sx + dx, ny = sy + dy;
                        if (nx < 0 || ny < 0 || nx >= nw || ny >= nh || !Free(nx * Step, ny * Step)) continue;
                        seen[ny * nw + nx] = true;
                        queue.Enqueue(ny * nw + nx);
                        started = true;
                    }
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                int x = n % nw, y = n / nw;
                Visit(x + 1, y); Visit(x - 1, y); Visit(x, y + 1); Visit(x, y - 1);
            }
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= nw || y >= nh) return;
                int i = y * nw + x;
                if (seen[i] || !Free(x * Step, y * Step)) return;
                seen[i] = true;
                queue.Enqueue(i);
            }
        }

        /// <summary>What a direct pickaxe route through a level costs (see <see cref="EstimateRoute"/>).</summary>
        public struct RouteEstimate
        {
            public bool Found;
            /// <summary>Length of the cheapest route in world pixels.</summary>
            public float Pixels;
            /// <summary>Estimated seconds for a player who knows the way (run, fall, dig with the pickaxe).</summary>
            public float Seconds;
            /// <summary>Pixels of the route that go through solid cells (digging).</summary>
            public float DugPixels;
            /// <summary>The longest straight drop through open air along the route (a free fall, in pixels).</summary>
            public float LongestDrop;
        }

        // Route time model (tuned to DigPlayerComponent / DigMaterials): run 36 px/s; falling ~150 px/s; climbing open
        // air (wall jumps, steps, short hops) ~22 px/s; digging = a pickaxe bite every 0.18 s, each bite opens about
        // 5 px of tunnel per ceil(toughness / PickPower) bites.
        public const float RunSpeed = 36f, FallSpeed = 150f, ClimbSpeed = 22f, TunnelPerBite = 5f, BiteSeconds = 0.18f;

        public static RouteEstimate EstimateRoute(DigLevelResult level) =>
            EstimateRoute(level.Cells, level.Width, level.Height, level.Spawn, level.Lift + new Vector2(0, -6), 10f);

        /// <summary>The cheapest pickaxe route from the spawn to the lift as body centres (px), spawn first (empty if none).
        /// Creature placement walks it (DigThreatPlanner).</summary>
        public static List<Vector2> RoutePath(DigLevelResult level)
        {
            var path = new List<Vector2>();
            EstimateRoute(level.Cells, level.Width, level.Height, level.Spawn, level.Lift + new Vector2(0, -6), 10f, path);
            return path;
        }

        /// <summary>
        /// Dijkstra over the same 2-cell lattice as <see cref="CanReach"/>: the cheapest time from the spawn to the
        /// lift for the 6x10 body, where open moves cost run / fall / climb time and moves into solid cells cost the
        /// pickaxe's tunnelling time for the toughest cell in the body box. Bedrock and magma block. Gravity is only
        /// modelled as cheap falls and dear climbs, so it is an estimate of a player who knows the way, not a bot run.
        /// </summary>
        public static RouteEstimate EstimateRoute(byte[] cells, int width, int height, Vector2 from, Vector2 to, float reach, List<Vector2> path = null)
        {
            int nw = width / Step, nh = height / Step;
            // Toughest cell (0 = open, -1 = blocked) per body box at each lattice node.
            var box = new int[nw * nh];
            for (int ny = 0; ny < nh; ny++)
                for (int nx = 0; nx < nw; nx++)
                {
                    int x0 = nx * Step, y0 = ny * Step, worst = 0;
                    if (x0 + BodyWidth > width || y0 + BodyHeight > height) { box[ny * nw + nx] = -1; continue; }
                    for (int y = y0; y < y0 + BodyHeight && worst >= 0; y++)
                        for (int x = x0; x < x0 + BodyWidth; x++)
                        {
                            byte c = cells[y * width + x];
                            if (c == 0) continue;
                            if (IsBlocking(c)) { worst = -1; break; }
                            worst = Math.Max(worst, DigMaterials.Toughness((DigCellType)c));
                        }
                    box[ny * nw + nx] = worst;
                }

            var cost = new float[nw * nh];
            var prev = new int[nw * nh];
            for (int i = 0; i < cost.Length; i++) { cost[i] = float.MaxValue; prev[i] = -1; }
            var queue = new PriorityQueue<int, float>();
            int sx = (int)(from.X - BodyWidth / 2f) / Step, sy = (int)(from.Y - BodyHeight / 2f) / Step;
            for (int r = 0; r <= 6; r++)
            {
                bool any = false;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int nx = sx + dx, ny = sy + dy;
                        if (nx < 0 || ny < 0 || nx >= nw || ny >= nh || box[ny * nw + nx] != 0) continue;
                        cost[ny * nw + nx] = 0f;
                        queue.Enqueue(ny * nw + nx, 0f);
                        any = true;
                    }
                if (any) break;
            }
            float reachSq = reach * reach;
            int goal = -1;
            while (queue.TryDequeue(out int n, out float c))
            {
                if (c > cost[n]) continue;
                int x = n % nw, y = n / nw;
                if (Vector2.DistanceSquared(new Vector2(x * Step + BodyWidth / 2f, y * Step + BodyHeight / 2f), to) <= reachSq) { goal = n; break; }
                Relax(n, x + 1, y, 0); Relax(n, x - 1, y, 0); Relax(n, x, y + 1, 1); Relax(n, x, y - 1, -1);
            }
            var result = new RouteEstimate();
            if (goal < 0) return result;
            result.Found = true;
            result.Seconds = cost[goal];
            float run = 0f;
            for (int n = goal; prev[n] >= 0; n = prev[n])
            {
                int p = prev[n];
                result.Pixels += Step;
                if (box[n] > 0) result.DugPixels += Step;
                bool fall = n - p == nw && box[n] == 0;
                run = fall ? run + Step : 0f;
                result.LongestDrop = Math.Max(result.LongestDrop, run);
            }
            if (path != null)
            {
                for (int n = goal; n >= 0; n = prev[n]) path.Add(new Vector2((n % nw) * Step + BodyWidth / 2f, (n / nw) * Step + BodyHeight / 2f));
                path.Reverse();
            }
            return result;

            void Relax(int from, int x, int y, int vertical)
            {
                if (x < 0 || y < 0 || x >= nw || y >= nh) return;
                int i = y * nw + x;
                int tough = box[i];
                if (tough < 0) return;
                float step;
                if (tough == 0) step = Step / (vertical > 0 ? FallSpeed : vertical < 0 ? ClimbSpeed : RunSpeed);
                else
                {
                    int bites = (tough + DigMaterials.PickPower - 1) / DigMaterials.PickPower;
                    step = Step / (TunnelPerBite / (bites * BiteSeconds));
                }
                float next = cost[from] + step;
                if (next >= cost[i]) return;
                cost[i] = next;
                prev[i] = from;
                queue.Enqueue(i, next);
            }
        }

        /// <summary>Template-level check (chars): every listed exit and the E / L marker connect through chars that
        /// are not B or m, with a 2x2-char opening everywhere (room for the body after the edge noise).</summary>
        public static bool TemplateExitsConnect(DigRoomTemplate t, out string problem)
        {
            problem = null;
            int w = t.Width, h = t.Height;
            bool Free(int x, int y)
            {
                if (x < 0 || y < 0 || x + 1 >= w || y + 1 >= h) return false;
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                        if (DigRoomTemplates.IsUncuttable(t.Rows[y + j][x + i])) return false;
                return true;
            }
            var targets = new List<(string name, List<Point> cells)>();
            foreach (DigExits exit in new[] { DigExits.Left, DigExits.Right, DigExits.Up, DigExits.Down })
                if ((t.Exits & exit) != 0)
                {
                    var strip = new List<Point>(DigRoomTemplates.ExitStrip(exit));
                    foreach (var p in strip)
                        if (!DigRoomTemplates.IsOpen(t.Rows[p.Y][p.X])) { problem = $"{t.Name}: exit {exit} not open at {p}"; return false; }
                    // The 2x2 test window sits up/left of a cell: widen the strip by one so edge windows count.
                    var widened = new List<Point>(strip);
                    foreach (var p in strip) { widened.Add(new Point(p.X - 1, p.Y)); widened.Add(new Point(p.X, p.Y - 1)); }
                    targets.Add((exit.ToString(), widened));
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (t.Rows[y][x] == 'E' || t.Rows[y][x] == 'L')
                        targets.Add((t.Rows[y][x].ToString(), new List<Point> { new(x, y), new(x - 1, y), new(x, y - 1), new(x - 1, y - 1) }));
            if (targets.Count < 2) return true;

            Point? start = null;
            foreach (var p in targets[0].cells) if (Free(p.X, p.Y)) { start = p; break; }
            if (start == null) { problem = $"{t.Name}: {targets[0].name} has no free 2x2 opening"; return false; }
            var seen = new HashSet<Point> { start.Value };
            var queue = new Queue<Point>();
            queue.Enqueue(start.Value);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var n in new[] { new Point(p.X + 1, p.Y), new Point(p.X - 1, p.Y), new Point(p.X, p.Y + 1), new Point(p.X, p.Y - 1) })
                    if (!seen.Contains(n) && Free(n.X, n.Y)) { seen.Add(n); queue.Enqueue(n); }
            }
            for (int i = 1; i < targets.Count; i++)
            {
                bool hit = false;
                foreach (var p in targets[i].cells) if (seen.Contains(p)) { hit = true; break; }
                if (!hit) { problem = $"{t.Name}: {targets[0].name} does not reach {targets[i].name}"; return false; }
            }
            return true;
        }
    }
}
