using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Data
{
    /// <summary>
    /// A blocked/free grid on the ground plane (meters) for walkers on uneven ground: cells a body may not enter
    /// (cliffs, deep water, walls). Routes come from flow fields (Dijkstra from the goal cell, 8 neighbours, no corner
    /// cutting) cached per goal cell, so a crowd heading to the same place shares one field.
    /// Built by <see cref="GroundNavigation"/> from a walkability rule plus its blocker boxes.
    /// </summary>
    public sealed class GroundWalkGrid
    {
        public readonly Vector2 Origin;
        public readonly float CellSize;
        public readonly int Columns, Rows;
        private readonly bool[] _blocked;
        private readonly Dictionary<int, float[]> _fields = new Dictionary<int, float[]>();
        private readonly LinkedList<int> _fieldOrder = new LinkedList<int>();
        private const int MaxCachedFields = 32;
        private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public GroundWalkGrid(Vector2 origin, float cellSize, int columns, int rows)
        {
            Origin = origin;
            CellSize = cellSize;
            Columns = columns;
            Rows = rows;
            _blocked = new bool[columns * rows];
        }

        public int FieldsBuilt { get; private set; }

        public bool InGrid(int i, int j) => i >= 0 && j >= 0 && i < Columns && j < Rows;

        public bool IsBlocked(int i, int j) => !InGrid(i, j) || _blocked[j * Columns + i];

        public void SetBlocked(int i, int j, bool blocked)
        {
            if (InGrid(i, j)) _blocked[j * Columns + i] = blocked;
        }

        /// <summary>Clears cached routes (call after changing cells).</summary>
        public void Invalidate()
        {
            _fields.Clear();
            _fieldOrder.Clear();
        }

        public (int I, int J) Cell(float x, float z) =>
            ((int)MathF.Floor((x - Origin.X) / CellSize), (int)MathF.Floor((z - Origin.Y) / CellSize));

        public Vector2 CellCenter(int i, int j) => Origin + new Vector2((i + .5f) * CellSize, (j + .5f) * CellSize);

        public bool IsBlockedAt(float x, float z)
        {
            var (i, j) = Cell(x, z);
            return IsBlocked(i, j);
        }

        /// <summary>Blocks every cell a box touches.</summary>
        public void BlockBox(GroundBox b)
        {
            var (i0, j0) = Cell(b.MinX, b.MinZ);
            var (i1, j1) = Cell(b.MaxX - 1e-4f, b.MaxZ - 1e-4f);
            for (int j = Math.Max(0, j0); j <= Math.Min(Rows - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(Columns - 1, i1); i++)
                    _blocked[j * Columns + i] = true;
        }

        /// <summary>True when no blocked cell lies on the segment (every cell the line passes through is checked).</summary>
        public bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            float fx = (from.X - Origin.X) / CellSize, fz = (from.Y - Origin.Y) / CellSize;
            float tx = (to.X - Origin.X) / CellSize, tz = (to.Y - Origin.Y) / CellSize;
            int i = (int)MathF.Floor(fx), j = (int)MathF.Floor(fz);
            int ti = (int)MathF.Floor(tx), tj = (int)MathF.Floor(tz);
            float dx = tx - fx, dz = tz - fz;
            int stepI = dx > 0 ? 1 : -1, stepJ = dz > 0 ? 1 : -1;
            float tDeltaX = MathF.Abs(dx) < 1e-6f ? float.MaxValue : MathF.Abs(1f / dx);
            float tDeltaZ = MathF.Abs(dz) < 1e-6f ? float.MaxValue : MathF.Abs(1f / dz);
            float tMaxX = MathF.Abs(dx) < 1e-6f ? float.MaxValue : (dx > 0 ? (i + 1 - fx) : (fx - i)) * tDeltaX;
            float tMaxZ = MathF.Abs(dz) < 1e-6f ? float.MaxValue : (dz > 0 ? (j + 1 - fz) : (fz - j)) * tDeltaZ;
            int guard = Columns + Rows + 8;
            while (guard-- > 0)
            {
                if (i == ti && j == tj) return true;
                if (tMaxX < tMaxZ - 1e-6f)
                {
                    if (tMaxX > 1f) return true;
                    i += stepI; tMaxX += tDeltaX;
                }
                else if (tMaxZ < tMaxX - 1e-6f)
                {
                    if (tMaxZ > 1f) return true;
                    j += stepJ; tMaxZ += tDeltaZ;
                }
                else
                {
                    if (tMaxX > 1f) return true;
                    // Exactly through a corner: both side cells must be free.
                    if (IsBlocked(i + stepI, j) || IsBlocked(i, j + stepJ)) return false;
                    i += stepI; j += stepJ; tMaxX += tDeltaX; tMaxZ += tDeltaZ;
                }
                if (IsBlocked(i, j)) return false;
            }
            return true;
        }

        /// <summary>The free cell nearest to (i, j) within <paramref name="maxRing"/> rings, or (i, j) itself.</summary>
        public (int I, int J) NearestFree(int i, int j, int maxRing = 8)
        {
            if (!IsBlocked(i, j)) return (i, j);
            for (int r = 1; r <= maxRing; r++)
            {
                (int, int) best = (int.MinValue, 0);
                float bd = float.MaxValue;
                for (int dj = -r; dj <= r; dj++)
                    for (int di = -r; di <= r; di++)
                    {
                        if (Math.Max(Math.Abs(di), Math.Abs(dj)) != r || IsBlocked(i + di, j + dj)) continue;
                        float d = di * di + dj * dj;
                        if (d < bd) { bd = d; best = (i + di, j + dj); }
                    }
                if (best.Item1 != int.MinValue) return best;
            }
            return (i, j);
        }

        /// <summary>Distance (meters along free cells) from every cell to the goal cell; +inf = unreachable.</summary>
        public float[] FieldTo(int gi, int gj)
        {
            (gi, gj) = NearestFree(Math.Clamp(gi, 0, Columns - 1), Math.Clamp(gj, 0, Rows - 1));
            int key = gj * Columns + gi;
            if (_fields.TryGetValue(key, out var cached))
            {
                _fieldOrder.Remove(key);
                _fieldOrder.AddFirst(key);
                return cached;
            }
            var dist = new float[Columns * Rows];
            Array.Fill(dist, float.PositiveInfinity);
            var open = new PriorityQueue<int, float>();
            dist[key] = 0f;
            open.Enqueue(key, 0f);
            while (open.TryDequeue(out int c, out float d))
            {
                if (d > dist[c]) continue;
                int ci = c % Columns, cj = c / Columns;
                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + Dx[k], nj = cj + Dz[k];
                    if (IsBlocked(ni, nj)) continue;
                    if (k >= 4 && (IsBlocked(ci + Dx[k], cj) || IsBlocked(ci, cj + Dz[k]))) continue;
                    float nd = d + (k >= 4 ? 1.41421356f : 1f) * CellSize;
                    int n = nj * Columns + ni;
                    if (nd >= dist[n]) continue;
                    dist[n] = nd;
                    open.Enqueue(n, nd);
                }
            }
            FieldsBuilt++;
            _fields[key] = dist;
            _fieldOrder.AddFirst(key);
            while (_fieldOrder.Count > MaxCachedFields)
            {
                _fields.Remove(_fieldOrder.Last.Value);
                _fieldOrder.RemoveLast();
            }
            return dist;
        }

        /// <summary>
        /// Where to walk next from <paramref name="from"/> toward <paramref name="to"/>: the target when in sight,
        /// otherwise the farthest cell down the flow field that is still in a straight line of sight.
        /// </summary>
        public Vector2 NextWaypoint(Vector2 from, Vector2 to)
        {
            if (HasLineOfSight(from, to)) return to;
            var (gi, gj) = Cell(to.X, to.Y);
            var field = FieldTo(gi, gj);
            var (si, sj) = Cell(from.X, from.Y);
            if (!InGrid(si, sj)) return to;
            if (IsBlocked(si, sj)) (si, sj) = NearestFree(si, sj, 3);
            int ci = si, cj = sj;
            if (float.IsPositiveInfinity(field[cj * Columns + ci])) return to; // unreachable: head straight (and slide)
            Vector2 best = CellCenter(ci, cj);
            for (int step = 0; step < 40; step++)
            {
                float here = field[cj * Columns + ci];
                if (here <= 0f) { best = to; break; }
                int bi = -1, bj = -1;
                float bd = here;
                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + Dx[k], nj = cj + Dz[k];
                    if (!InGrid(ni, nj)) continue;
                    // Same rule as the field: no cutting a blocked corner on a diagonal step.
                    if (Dx[k] != 0 && Dz[k] != 0 && (IsBlocked(ci + Dx[k], cj) || IsBlocked(ci, cj + Dz[k]))) continue;
                    float nd = field[nj * Columns + ni];
                    if (nd < bd) { bd = nd; bi = ni; bj = nj; }
                }
                if (bi < 0) break;
                ci = bi; cj = bj;
                Vector2 c = CellCenter(ci, cj);
                if (step == 0 || HasLineOfSight(from, c)) best = c; // the first neighbour is always safe (no corner cutting)
                else break;
            }
            return best;
        }
    }
}
