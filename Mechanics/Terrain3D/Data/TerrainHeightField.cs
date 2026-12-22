using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Data
{
    /// <summary>
    /// A walkable overlay above the terrain (a bridge deck, a plank over a gap): inside its rectangle the ground is at
    /// <see cref="Height"/> and walkable while <see cref="Enabled"/>.
    /// </summary>
    public sealed class TerrainDeck
    {
        public string Id = string.Empty;
        public Vector2 Min, Max;
        public float Height;
        public bool Enabled;
        public bool Contains(float x, float z) => x >= Min.X && x <= Max.X && z >= Min.Y && z <= Max.Y;
    }

    /// <summary>
    /// A heightmap terrain in meters: <see cref="Columns"/> x <see cref="Rows"/> square cells of <see cref="CellSize"/>
    /// starting at <see cref="Origin"/> (min X, min Z), heights stored per corner sample. Each cell is two triangles split
    /// along the (i, j) - (i + 1, j + 1) diagonal, so <see cref="HeightAt"/> matches the rendered mesh exactly.
    /// A cell is walkable when its slope is under <see cref="MaxWalkSlope"/> and it is not under more than
    /// <see cref="MaxWadeDepth"/> of water; enabled <see cref="Decks"/> are always walkable.
    /// <see cref="Surface"/> is one byte per cell whose meaning belongs to the game (grass, path, rock...).
    /// </summary>
    public sealed class TerrainHeightField
    {
        public readonly Vector2 Origin;
        public readonly float CellSize;
        public readonly int Columns, Rows;
        /// <summary>(Columns + 1) * (Rows + 1) samples, row-major by Z: index = j * (Columns + 1) + i.</summary>
        public readonly float[] Heights;
        /// <summary>Columns * Rows bytes, game-defined surface per cell.</summary>
        public readonly byte[] Surface;
        /// <summary>Flat water level (meters); ground below it is under water. NegativeInfinity = no water.</summary>
        public float WaterLevel = float.NegativeInfinity;
        /// <summary>Steepest walkable slope, radians.</summary>
        public float MaxWalkSlope = MathHelper.ToRadians(36f);
        public float MaxWadeDepth = .2f;
        public readonly List<TerrainDeck> Decks = new List<TerrainDeck>();
        /// <summary>Bumped whenever walkability can change (decks toggled, heights edited): navigation rebuilds on it.</summary>
        public int Version { get; private set; } = 1;

        public TerrainHeightField(Vector2 origin, float cellSize, int columns, int rows)
        {
            if (columns < 1 || rows < 1 || cellSize <= 0f) throw new ArgumentException("terrain needs at least one cell");
            Origin = origin;
            CellSize = cellSize;
            Columns = columns;
            Rows = rows;
            Heights = new float[(columns + 1) * (rows + 1)];
            Surface = new byte[columns * rows];
        }

        public Vector2 Max => Origin + new Vector2(Columns * CellSize, Rows * CellSize);

        public void MarkChanged() => Version++;

        public float Sample(int i, int j)
        {
            i = Math.Clamp(i, 0, Columns);
            j = Math.Clamp(j, 0, Rows);
            return Heights[j * (Columns + 1) + i];
        }

        public void SetSample(int i, int j, float h) => Heights[j * (Columns + 1) + i] = h;

        /// <summary>World X/Z of sample (i, j).</summary>
        public Vector2 SamplePosition(int i, int j) => Origin + new Vector2(i * CellSize, j * CellSize);

        public bool Contains(float x, float z)
        {
            var m = Max;
            return x >= Origin.X && z >= Origin.Y && x <= m.X && z <= m.Y;
        }

        /// <summary>Cell index under a point, clamped to the field.</summary>
        public (int I, int J) CellAt(float x, float z)
        {
            int i = (int)MathF.Floor((x - Origin.X) / CellSize);
            int j = (int)MathF.Floor((z - Origin.Y) / CellSize);
            return (Math.Clamp(i, 0, Columns - 1), Math.Clamp(j, 0, Rows - 1));
        }

        public byte SurfaceAt(float x, float z)
        {
            var (i, j) = CellAt(x, z);
            return Surface[j * Columns + i];
        }

        public byte CellSurface(int i, int j) => Surface[Math.Clamp(j, 0, Rows - 1) * Columns + Math.Clamp(i, 0, Columns - 1)];

        /// <summary>Terrain height (no decks), clamped at the edges.</summary>
        public float TerrainHeightAt(float x, float z)
        {
            float fx = (x - Origin.X) / CellSize, fz = (z - Origin.Y) / CellSize;
            fx = MathHelper.Clamp(fx, 0f, Columns - 1e-4f);
            fz = MathHelper.Clamp(fz, 0f, Rows - 1e-4f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            float h00 = Sample(i, j), h10 = Sample(i + 1, j), h01 = Sample(i, j + 1), h11 = Sample(i + 1, j + 1);
            // Triangles (00,10,11) when u >= v and (00,11,01) otherwise.
            return u >= v ? h00 + (h10 - h00) * u + (h11 - h10) * v : h00 + (h11 - h01) * u + (h01 - h00) * v;
        }

        /// <summary>Ground height including enabled decks (what feet stand on).</summary>
        public float HeightAt(float x, float z)
        {
            float h = TerrainHeightAt(x, z);
            for (int k = 0; k < Decks.Count; k++)
            {
                var d = Decks[k];
                if (d.Enabled && d.Contains(x, z) && d.Height > h) h = d.Height;
            }
            return h;
        }

        public float HeightAt(Vector3 p) => HeightAt(p.X, p.Z);

        /// <summary>Unit surface normal of the terrain (decks are flat: up).</summary>
        public Vector3 NormalAt(float x, float z)
        {
            float e = CellSize * .5f;
            float hl = TerrainHeightAt(x - e, z), hr = TerrainHeightAt(x + e, z);
            float hd = TerrainHeightAt(x, z - e), hu = TerrainHeightAt(x, z + e);
            var n = new Vector3(hl - hr, 2f * e, hd - hu);
            return Vector3.Normalize(n);
        }

        /// <summary>Smooth normal at a sample (central differences), for meshes.</summary>
        public Vector3 SampleNormal(int i, int j)
        {
            float hl = Sample(i - 1, j), hr = Sample(i + 1, j), hd = Sample(i, j - 1), hu = Sample(i, j + 1);
            var n = new Vector3(hl - hr, 2f * CellSize, hd - hu);
            return Vector3.Normalize(n);
        }

        /// <summary>Slope of a cell in radians (the steepest of its gradient and its two diagonals).</summary>
        public float CellSlope(int i, int j)
        {
            float h00 = Sample(i, j), h10 = Sample(i + 1, j), h01 = Sample(i, j + 1), h11 = Sample(i + 1, j + 1);
            float gx = ((h10 + h11) - (h00 + h01)) / (2f * CellSize);
            float gz = ((h01 + h11) - (h00 + h10)) / (2f * CellSize);
            float g = MathF.Sqrt(gx * gx + gz * gz);
            float diag = MathF.Max(MathF.Abs(h11 - h00), MathF.Abs(h01 - h10)) / (CellSize * 1.41421356f);
            float edge = MathF.Max(MathF.Max(MathF.Abs(h10 - h00), MathF.Abs(h11 - h01)), MathF.Max(MathF.Abs(h01 - h00), MathF.Abs(h11 - h10))) / CellSize;
            return MathF.Atan(MathF.Max(g, MathF.Max(diag, edge * .85f)));
        }

        public float CellMinHeight(int i, int j) =>
            MathF.Min(MathF.Min(Sample(i, j), Sample(i + 1, j)), MathF.Min(Sample(i, j + 1), Sample(i + 1, j + 1)));

        /// <summary>Water depth over the terrain at a point (0 when dry or on a deck).</summary>
        public float WaterDepthAt(float x, float z)
        {
            if (float.IsNegativeInfinity(WaterLevel)) return 0f;
            if (OnDeck(x, z)) return 0f;
            return MathF.Max(0f, WaterLevel - TerrainHeightAt(x, z));
        }

        public bool OnDeck(float x, float z)
        {
            for (int k = 0; k < Decks.Count; k++)
                if (Decks[k].Enabled && Decks[k].Contains(x, z)) return true;
            return false;
        }

        /// <summary>True when a walker may stand in cell (i, j): gentle enough and not deep water, or on a deck.</summary>
        public bool IsCellWalkable(int i, int j)
        {
            if (i < 0 || j < 0 || i >= Columns || j >= Rows) return false;
            var c = Origin + new Vector2((i + .5f) * CellSize, (j + .5f) * CellSize);
            if (OnDeck(c.X, c.Y)) return true;
            if (CellSlope(i, j) > MaxWalkSlope) return false;
            if (!float.IsNegativeInfinity(WaterLevel) && WaterLevel - CellMinHeight(i, j) > MaxWadeDepth) return false;
            return true;
        }

        public bool IsWalkable(float x, float z)
        {
            if (!Contains(x, z)) return false;
            var (i, j) = CellAt(x, z);
            return IsCellWalkable(i, j);
        }

        public TerrainDeck Deck(string id)
        {
            foreach (var d in Decks) if (d.Id == id) return d;
            return null;
        }

        /// <summary>Turns a deck on/off (bumps <see cref="Version"/> when it changes).</summary>
        public void SetDeck(string id, bool enabled)
        {
            var d = Deck(id);
            if (d == null || d.Enabled == enabled) return;
            d.Enabled = enabled;
            MarkChanged();
        }

        /// <summary>
        /// First point where the segment from <paramref name="from"/> to <paramref name="to"/> goes under the ground
        /// (sampled every quarter cell), or null. Cameras use it to stay above hills.
        /// </summary>
        public Vector3? Raycast(Vector3 from, Vector3 to, float clearance = 0f)
        {
            Vector3 d = to - from;
            float len = d.Length();
            if (len < 1e-4f) return null;
            int steps = Math.Max(2, (int)(len / (CellSize * .25f)));
            for (int s = 1; s <= steps; s++)
            {
                Vector3 p = from + d * (s / (float)steps);
                if (p.Y >= HeightAt(p.X, p.Z) + clearance) continue;
                // Refine between the last point above and this one (a few halvings: centimeter accuracy).
                float lo = (s - 1) / (float)steps, hi = s / (float)steps;
                for (int k = 0; k < 10; k++)
                {
                    float mid = (lo + hi) * .5f;
                    Vector3 q = from + d * mid;
                    if (q.Y < HeightAt(q.X, q.Z) + clearance) hi = mid; else lo = mid;
                }
                return from + d * hi;
            }
            return null;
        }
    }
}
