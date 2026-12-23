using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.WorldPhase.Data
{
    /// <summary>
    /// A map that exists in two states (phase 0 and phase 1): only the cells that differ are stored, each with its value in
    /// both phases. <see cref="Flip"/> switches the phase and returns the cells with their new value, so the owner can
    /// write them into its own grid. No game types: the cell value is generic (a tile char, an id...).
    /// </summary>
    public sealed class PhaseLayers<T>
    {
        private readonly Dictionary<Point, (T a, T b)> _cells = new Dictionary<Point, (T, T)>();

        /// <summary>0 or 1.</summary>
        public int Phase { get; private set; }
        public int Count => _cells.Count;
        public IEnumerable<Point> Cells => _cells.Keys;

        /// <summary>Records a cell's value in each phase (a cell with the same value in both is ignored).</summary>
        public void Set(Point cell, T phase0, T phase1)
        {
            if (EqualityComparer<T>.Default.Equals(phase0, phase1)) { _cells.Remove(cell); return; }
            _cells[cell] = (phase0, phase1);
        }

        public bool Differs(Point cell) => _cells.ContainsKey(cell);

        /// <summary>The cell's value in <paramref name="phase"/>; false when the cell is the same in both phases.</summary>
        public bool TryGet(Point cell, int phase, out T value)
        {
            if (_cells.TryGetValue(cell, out var v)) { value = phase == 0 ? v.a : v.b; return true; }
            value = default;
            return false;
        }

        /// <summary>The cell's value in the other phase (the one a flip would bring), or <paramref name="same"/> if it does not change.</summary>
        public T AfterFlip(Point cell, T same) => TryGet(cell, 1 - Phase, out var v) ? v : same;

        /// <summary>Switches the phase; returns every stored cell with its value in the new phase.</summary>
        public List<(Point cell, T value)> Flip()
        {
            Phase = 1 - Phase;
            var changed = new List<(Point, T)>(_cells.Count);
            foreach (var kv in _cells) changed.Add((kv.Key, Phase == 0 ? kv.Value.a : kv.Value.b));
            return changed;
        }

        public void Clear() { _cells.Clear(); Phase = 0; }
    }

    /// <summary>When a flip is allowed: near an anchor (a rift), and never into something solid.</summary>
    public static class PhaseFlipRules
    {
        /// <summary>Is any anchor within <paramref name="reach"/> of <paramref name="at"/>?</summary>
        public static bool NearAnchor(Vector2 at, IEnumerable<Vector2> anchors, float reach)
        {
            foreach (var a in anchors) if (Vector2.DistanceSquared(at, a) <= reach * reach) return true;
            return false;
        }

        /// <summary>A body may flip only if none of the cells under its box would be solid afterwards.</summary>
        public static bool BodyFitsAfter(Rectangle body, int cellSize, Func<Point, bool> solidAfterFlip)
        {
            for (int y = body.Top / cellSize; y <= (body.Bottom - 1) / cellSize; y++)
                for (int x = body.Left / cellSize; x <= (body.Right - 1) / cellSize; x++)
                    if (solidAfterFlip(new Point(x, y))) return false;
            return true;
        }
    }
}
