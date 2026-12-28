using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Data
{
    /// <summary>
    /// Checks a wall layout on a coarse grid: which cells a body of <c>clearance</c> half-size can stand in, and whether all
    /// of them connect (no pocket a player could be shut in, every spawn point reachable). Pure; for tests and layout tools.
    /// </summary>
    public sealed class LayoutConnectivity
    {
        public readonly int Columns, Rows;
        public readonly float Cell;
        public readonly Rectangle Bounds;
        private readonly bool[,] _open;

        public LayoutConnectivity(Rectangle bounds, IEnumerable<Rectangle> walls, float clearance, float cell = 10f)
        {
            Bounds = bounds; Cell = cell;
            Columns = Math.Max(1, (int)(bounds.Width / cell));
            Rows = Math.Max(1, (int)(bounds.Height / cell));
            _open = new bool[Columns, Rows];
            var inflated = new List<RectangleF>();
            foreach (var w in walls) inflated.Add(new RectangleF(w.X - clearance, w.Y - clearance, w.Width + clearance * 2f, w.Height + clearance * 2f));
            for (int x = 0; x < Columns; x++)
                for (int y = 0; y < Rows; y++)
                {
                    var p = CellCenter(x, y);
                    bool open = p.X >= bounds.Left + clearance && p.X <= bounds.Right - clearance && p.Y >= bounds.Top + clearance && p.Y <= bounds.Bottom - clearance;
                    foreach (var r in inflated) if (open && r.Contains(p)) open = false;
                    _open[x, y] = open;
                }
        }

        private readonly struct RectangleF
        {
            public readonly float X, Y, W, H;
            public RectangleF(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
            public bool Contains(Vector2 p) => p.X >= X && p.X <= X + W && p.Y >= Y && p.Y <= Y + H;
        }

        public Vector2 CellCenter(int x, int y) => new(Bounds.X + (x + .5f) * Cell, Bounds.Y + (y + .5f) * Cell);
        public bool IsOpen(int x, int y) => x >= 0 && y >= 0 && x < Columns && y < Rows && _open[x, y];

        public bool IsOpenAt(Vector2 point)
        {
            int x = (int)((point.X - Bounds.X) / Cell), y = (int)((point.Y - Bounds.Y) / Cell);
            return IsOpen(x, y);
        }

        public int OpenCount()
        {
            int n = 0;
            foreach (bool b in _open) if (b) n++;
            return n;
        }

        /// <summary>Open cells reachable (4-way) from <paramref name="start"/> (0 when it is not open).</summary>
        public int ReachableFrom(Vector2 start)
        {
            int sx = (int)((start.X - Bounds.X) / Cell), sy = (int)((start.Y - Bounds.Y) / Cell);
            if (!IsOpen(sx, sy)) return 0;
            var seen = new bool[Columns, Rows];
            var queue = new Queue<(int, int)>();
            queue.Enqueue((sx, sy)); seen[sx, sy] = true;
            int count = 0;
            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                count++;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (!IsOpen(nx, ny) || seen[nx, ny]) continue;
                    seen[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }
            return count;
        }

        /// <summary>True when every open cell connects to every other one.</summary>
        public bool IsConnected()
        {
            for (int x = 0; x < Columns; x++)
                for (int y = 0; y < Rows; y++)
                    if (_open[x, y]) return ReachableFrom(CellCenter(x, y)) == OpenCount();
            return false;
        }
    }
}
