using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Collision.Data
{
    /// <summary>
    /// Broad phase for "many small things vs many bodies" (bullets vs enemies): items are inserted by bounds into square
    /// cells; a query returns the items whose cells overlap a rectangle, in INSERTION ORDER, without duplicates, so a
    /// caller that used to scan a list in order gets the same candidates in the same order (results stay identical).
    /// Reuse one instance per system: <see cref="Clear"/> keeps the allocated cells.
    /// </summary>
    public sealed class SpatialGrid
    {
        private readonly int _cellSize;
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        private readonly Stack<List<int>> _spare = new Stack<List<int>>();
        private readonly List<long> _used = new List<long>();
        private int[] _stamp = new int[64];
        private int _query;

        public SpatialGrid(int cellSize = 64) { _cellSize = Math.Max(8, cellSize); }

        public int Count { get; private set; }

        public void Clear()
        {
            foreach (long key in _used) { var list = _cells[key]; list.Clear(); _spare.Push(list); _cells.Remove(key); }
            _used.Clear();
            Count = 0;
        }

        private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        private int Cell(float v) => (int)MathF.Floor(v / _cellSize);

        /// <summary>Adds item <paramref name="index"/> (0, 1, 2... in the order the caller wants back) covering <paramref name="bounds"/>.</summary>
        public void Insert(int index, Rectangle bounds)
        {
            Count = Math.Max(Count, index + 1);
            int x0 = Cell(bounds.Left), x1 = Cell(bounds.Right), y0 = Cell(bounds.Top), y1 = Cell(bounds.Bottom);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    long key = Key(x, y);
                    if (!_cells.TryGetValue(key, out var list))
                    {
                        list = _spare.Count > 0 ? _spare.Pop() : new List<int>(8);
                        _cells[key] = list;
                        _used.Add(key);
                    }
                    list.Add(index);
                }
        }

        /// <summary>Fills <paramref name="results"/> (cleared first) with the items near <paramref name="area"/>, ascending.</summary>
        public void Query(Rectangle area, List<int> results)
        {
            results.Clear();
            if (Count == 0) return;
            if (_stamp.Length < Count) Array.Resize(ref _stamp, Math.Max(Count, _stamp.Length * 2));
            if (++_query == int.MaxValue) { Array.Clear(_stamp); _query = 1; }
            int x0 = Cell(area.Left), x1 = Cell(area.Right), y0 = Cell(area.Top), y1 = Cell(area.Bottom);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    if (!_cells.TryGetValue(Key(x, y), out var list)) continue;
                    foreach (int index in list)
                    {
                        if (_stamp[index] == _query) continue;
                        _stamp[index] = _query;
                        results.Add(index);
                    }
                }
            if (results.Count > 1) results.Sort();
        }
    }
}
