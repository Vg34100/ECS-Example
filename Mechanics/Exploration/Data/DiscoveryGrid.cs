using System;
using System.Text;

namespace ECS_Base.Mechanics.Exploration.Data
{
    /// <summary>
    /// Which cells of a world map have been seen, for a map screen that fills in as you explore. The world is cut
    /// into <see cref="CellWidth"/> x <see cref="CellHeight"/> rectangles; <see cref="Reveal"/> marks every cell a view
    /// rectangle touches. Saves as a compact string of '0'/'1'. No game types.
    /// </summary>
    public sealed class DiscoveryGrid
    {
        public int Columns { get; }
        public int Rows { get; }
        public int CellWidth { get; }
        public int CellHeight { get; }
        private readonly bool[] _seen;

        public DiscoveryGrid(int worldWidth, int worldHeight, int cellWidth, int cellHeight)
        {
            CellWidth = Math.Max(1, cellWidth);
            CellHeight = Math.Max(1, cellHeight);
            Columns = Math.Max(1, (worldWidth + CellWidth - 1) / CellWidth);
            Rows = Math.Max(1, (worldHeight + CellHeight - 1) / CellHeight);
            _seen = new bool[Columns * Rows];
        }

        public bool IsSeen(int column, int row) => column >= 0 && row >= 0 && column < Columns && row < Rows && _seen[row * Columns + column];

        /// <summary>Is the world point inside a seen cell?</summary>
        public bool IsSeenAt(float x, float y) => IsSeen((int)Math.Floor(x / CellWidth), (int)Math.Floor(y / CellHeight));

        public int SeenCount
        {
            get { int n = 0; foreach (var s in _seen) if (s) n++; return n; }
        }

        public float Fraction => _seen.Length == 0 ? 0f : SeenCount / (float)_seen.Length;

        /// <summary>Marks the cells overlapping the rectangle (world units). Returns how many were new.</summary>
        public int Reveal(float left, float top, float width, float height)
        {
            int c0 = Math.Max(0, (int)Math.Floor(left / CellWidth)), c1 = Math.Min(Columns - 1, (int)Math.Floor((left + width) / CellWidth));
            int r0 = Math.Max(0, (int)Math.Floor(top / CellHeight)), r1 = Math.Min(Rows - 1, (int)Math.Floor((top + height) / CellHeight));
            int added = 0;
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    int i = r * Columns + c;
                    if (_seen[i]) continue;
                    _seen[i] = true;
                    added++;
                }
            return added;
        }

        public void RevealAll() { for (int i = 0; i < _seen.Length; i++) _seen[i] = true; }

        public string Save()
        {
            var sb = new StringBuilder(_seen.Length);
            foreach (var s in _seen) sb.Append(s ? '1' : '0');
            return sb.ToString();
        }

        /// <summary>Loads a <see cref="Save"/> string; a different size or bad characters load what fits.</summary>
        public void Load(string data)
        {
            Array.Clear(_seen, 0, _seen.Length);
            if (string.IsNullOrEmpty(data)) return;
            for (int i = 0; i < _seen.Length && i < data.Length; i++) _seen[i] = data[i] == '1';
        }
    }
}
