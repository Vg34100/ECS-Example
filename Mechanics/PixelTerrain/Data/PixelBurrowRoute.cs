using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Data
{
    /// <summary>Which pixels a burrower may tunnel through (solid and soft enough to dig).</summary>
    public interface IPixelBurrowGrid
    {
        bool CanBurrow(int x, int y);
    }

    /// <summary>
    /// Route search for something that lives inside the rock (generic: no game types). A lattice of points
    /// <c>step</c> px apart covers the box around start and goal; a point is open when it and the points <c>margin</c> px
    /// to each side (and diagonally) can all be burrowed, so a tunnel of radius under <c>margin</c> along the route stays
    /// inside solid rock and never cuts across an open cave. Breadth-first from the start (always open, it may already sit
    /// in its own tunnel) to the open point nearest the goal; 8-way moves. The route is the list of centre points.
    /// </summary>
    public static class PixelBurrowRoute
    {
        public static bool IsOpen<TGrid>(TGrid grid, int x, int y, int margin) where TGrid : IPixelBurrowGrid
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (!grid.CanBurrow(x + dx * margin, y + dy * margin)) return false;
            return true;
        }

        /// <summary>
        /// Finds a route through burrowable rock from <paramref name="from"/> toward <paramref name="goal"/>. Returns false
        /// when no open point is within <paramref name="arriveWithin"/> px of the goal; otherwise <paramref name="route"/>
        /// ends at the reachable open point nearest the goal (the start point is not included).
        /// </summary>
        public static bool TryFind<TGrid>(TGrid grid, Vector2 from, Vector2 goal, int step, int margin, int window, float arriveWithin, out Vector2[] route)
            where TGrid : IPixelBurrowGrid
        {
            route = Array.Empty<Vector2>();
            step = Math.Max(1, step);
            int minX = (int)Math.Min(from.X, goal.X) - window, minY = (int)Math.Min(from.Y, goal.Y) - window;
            int maxX = (int)Math.Max(from.X, goal.X) + window, maxY = (int)Math.Max(from.Y, goal.Y) + window;
            int cols = (maxX - minX) / step + 1, rows = (maxY - minY) / step + 1;
            if (cols <= 0 || rows <= 0 || (long)cols * rows > 200_000) return false;
            int Index(int c, int r) => r * cols + c;
            Vector2 At(int i) => new Vector2(minX + (i % cols) * step, minY + (i / cols) * step);
            int sc = Math.Clamp((int)MathF.Round((from.X - minX) / step), 0, cols - 1), sr = Math.Clamp((int)MathF.Round((from.Y - minY) / step), 0, rows - 1);
            var parent = new int[cols * rows];
            Array.Fill(parent, -2);
            int start = Index(sc, sr);
            parent[start] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            int best = start;
            float bestD = Vector2.DistanceSquared(At(start), goal);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int c = i % cols, r = i / cols;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nc = c + dx, nr = r + dy;
                        if (nc < 0 || nr < 0 || nc >= cols || nr >= rows) continue;
                        int n = Index(nc, nr);
                        if (parent[n] != -2) continue;
                        var p = At(n);
                        if (!IsOpen(grid, (int)p.X, (int)p.Y, margin)) { parent[n] = -3; continue; }
                        parent[n] = i;
                        float d = Vector2.DistanceSquared(p, goal);
                        if (d < bestD) { bestD = d; best = n; }
                        queue.Enqueue(n);
                    }
            }
            if (MathF.Sqrt(bestD) > arriveWithin) return false;
            var points = new List<Vector2>();
            for (int i = best; i != start && i >= 0; i = parent[i]) points.Add(At(i));
            points.Reverse();
            route = points.ToArray();
            return true;
        }
    }
}
