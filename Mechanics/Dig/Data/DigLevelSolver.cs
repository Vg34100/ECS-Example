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
