using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering.Data
{
    /// <summary>
    /// A clutter meter: how much of a circular area (e.g. around the player's ship) is covered by drawn shapes. Shapes are
    /// stamped onto a coarse grid of cells (<see cref="CellSize"/> px); <see cref="Fraction"/> is the share of cells inside
    /// the circle that any shape touched. Pure CPU, no GPU, so tests and autoplay logs can use it.
    /// </summary>
    public sealed class CoverageGrid
    {
        public Vector2 Center { get; }
        public float Radius { get; }
        public float CellSize { get; }
        private readonly int _cells;
        private readonly bool[] _covered;
        private readonly bool[] _inside;
        private readonly int _insideCount;
        private readonly Vector2 _origin;

        public CoverageGrid(Vector2 center, float radius, float cellSize = 2f)
        {
            Center = center;
            Radius = Math.Max(1f, radius);
            CellSize = Math.Max(.5f, cellSize);
            _cells = (int)MathF.Ceiling(Radius * 2f / CellSize);
            _origin = center - new Vector2(Radius);
            _covered = new bool[_cells * _cells];
            _inside = new bool[_cells * _cells];
            for (int y = 0; y < _cells; y++)
                for (int x = 0; x < _cells; x++)
                {
                    Vector2 c = CellCenter(x, y);
                    bool inside = Vector2.DistanceSquared(c, center) <= Radius * Radius;
                    _inside[y * _cells + x] = inside;
                    if (inside) _insideCount++;
                }
        }

        public int InsideCells => _insideCount;

        private Vector2 CellCenter(int x, int y) => _origin + new Vector2((x + .5f) * CellSize, (y + .5f) * CellSize);

        /// <summary>Share (0..1) of the circle's cells covered by at least one stamped shape.</summary>
        public float Fraction
        {
            get
            {
                if (_insideCount == 0) return 0f;
                int covered = 0;
                for (int i = 0; i < _covered.Length; i++) if (_covered[i] && _inside[i]) covered++;
                return covered / (float)_insideCount;
            }
        }

        public void Clear() => Array.Clear(_covered, 0, _covered.Length);

        /// <summary>A line from <paramref name="a"/> to <paramref name="b"/>, <paramref name="thickness"/> px wide.</summary>
        public void StampSegment(Vector2 a, Vector2 b, float thickness)
        {
            float half = Math.Max(thickness, CellSize * .5f) * .5f;
            ForCellsInBox(Vector2.Min(a, b) - new Vector2(half), Vector2.Max(a, b) + new Vector2(half), c => DistanceToSegment(c, a, b) <= half + CellSize * .35f);
        }

        /// <summary>A filled disc.</summary>
        public void StampDisc(Vector2 center, float radius) =>
            ForCellsInBox(center - new Vector2(radius), center + new Vector2(radius), c => Vector2.Distance(c, center) <= radius + CellSize * .35f);

        /// <summary>A circle outline of <paramref name="thickness"/>.</summary>
        public void StampRing(Vector2 center, float radius, float thickness)
        {
            float half = Math.Max(thickness, CellSize * .5f) * .5f;
            ForCellsInBox(center - new Vector2(radius + half), center + new Vector2(radius + half),
                c => MathF.Abs(Vector2.Distance(c, center) - radius) <= half + CellSize * .35f);
        }

        private void ForCellsInBox(Vector2 min, Vector2 max, Func<Vector2, bool> hit)
        {
            int x0 = Math.Max(0, (int)MathF.Floor((min.X - _origin.X) / CellSize));
            int y0 = Math.Max(0, (int)MathF.Floor((min.Y - _origin.Y) / CellSize));
            int x1 = Math.Min(_cells - 1, (int)MathF.Floor((max.X - _origin.X) / CellSize));
            int y1 = Math.Min(_cells - 1, (int)MathF.Floor((max.Y - _origin.Y) / CellSize));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int index = y * _cells + x;
                    if (_covered[index] || !_inside[index]) continue;
                    if (hit(CellCenter(x, y))) _covered[index] = true;
                }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSquared = ab.LengthSquared();
            if (lengthSquared < 1e-6f) return Vector2.Distance(p, a);
            float t = Math.Clamp(Vector2.Dot(p - a, ab) / lengthSquared, 0f, 1f);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
