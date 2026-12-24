using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.WorldMap.Data
{
    /// <summary>A named place on a <see cref="WorldMapField"/> (a level, a shop...), at the center of a cell.</summary>
    public readonly struct WorldMapSpot
    {
        public readonly string Id;
        public readonly Point Cell;
        public WorldMapSpot(string id, Point cell) { Id = id; Cell = cell; }
    }

    /// <summary>
    /// A walkable overworld made of text rows (one char per cell). Some chars are always open, some never, and gate chars
    /// open when their requirement key is met (the game decides what a key means). Spots are named cells. No game types:
    /// the game supplies the rows, the open chars, the gate keys and the requirement check.
    /// </summary>
    public sealed class WorldMapField
    {
        public readonly int Width, Height, CellSize;
        public readonly string[] Rows;
        private readonly HashSet<char> _open;
        private readonly Dictionary<char, string> _gates = new Dictionary<char, string>();
        public readonly List<WorldMapSpot> Spots = new List<WorldMapSpot>();

        public WorldMapField(string[] rows, int cellSize, string openChars, IEnumerable<(char Cell, string Key)> gates, IEnumerable<(string Id, int X, int Y)> spots)
        {
            Rows = rows;
            Height = rows.Length;
            Width = rows.Length > 0 ? rows[0].Length : 0;
            CellSize = cellSize;
            _open = new HashSet<char>(openChars);
            foreach (var (c, key) in gates) _gates[c] = key;
            foreach (var (id, x, y) in spots) Spots.Add(new WorldMapSpot(id, new Point(x, y)));
        }

        public int PixelWidth => Width * CellSize;
        public int PixelHeight => Height * CellSize;

        public char At(int x, int y) => x < 0 || y < 0 || y >= Height || x >= Rows[y].Length ? '\0' : Rows[y][x];
        public Point CellOf(Vector2 p) => new Point((int)MathF.Floor(p.X / CellSize), (int)MathF.Floor(p.Y / CellSize));
        public Vector2 CenterOf(Point cell) => new Vector2((cell.X + 0.5f) * CellSize, (cell.Y + 0.5f) * CellSize);

        public bool IsGate(char c) => _gates.ContainsKey(c);
        public string GateKey(char c) => _gates.TryGetValue(c, out var k) ? k : null;

        /// <summary>True when the cell can be walked on: an open char, or a gate whose key <paramref name="meets"/> accepts.</summary>
        public bool IsWalkable(int x, int y, Func<string, bool> meets)
        {
            char c = At(x, y);
            if (_open.Contains(c)) return true;
            return _gates.TryGetValue(c, out var key) && meets != null && meets(key);
        }

        public int IndexOf(string id) => Spots.FindIndex(s => s.Id == id);

        /// <summary>The spot whose cell center is within <paramref name="radius"/> pixels, or -1.</summary>
        public int SpotAt(Vector2 position, float radius)
        {
            int best = -1;
            float bestD = radius * radius;
            for (int i = 0; i < Spots.Count; i++)
            {
                float d = Vector2.DistanceSquared(position, CenterOf(Spots[i].Cell));
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Cells reachable from <paramref name="start"/> (4-way flood fill) with the given requirement check.</summary>
        public HashSet<Point> Reachable(Point start, Func<string, bool> meets)
        {
            var seen = new HashSet<Point> { start };
            var queue = new Queue<Point>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                {
                    var n = new Point(p.X + d.X, p.Y + d.Y);
                    if (!seen.Contains(n) && IsWalkable(n.X, n.Y, meets)) { seen.Add(n); queue.Enqueue(n); }
                }
            }
            return seen;
        }
    }

    /// <summary>
    /// Free walking on a <see cref="WorldMapField"/>: a small box moved with the stick, each axis on its own so walls are
    /// slid along. Corner help nudges the walker round a cell corner it only clips.
    /// </summary>
    public struct WorldMapWalker
    {
        public Vector2 Position;
        public Vector2 Facing;
        public float Speed;
        public float HalfSize;
        public bool Moving;
        /// <summary>Distance walked (for step sounds / animation).</summary>
        public float Walked;
        /// <summary>The blocked cell the last step ran into, or (-1,-1).</summary>
        public Point Bumped;

        public WorldMapWalker(Vector2 position, float speed = 110f, float halfSize = 5f)
        {
            Position = position;
            Facing = new Vector2(0, 1);
            Speed = speed;
            HalfSize = halfSize;
            Moving = false;
            Walked = 0f;
            Bumped = new Point(-1, -1);
        }

        public void Step(WorldMapField field, Vector2 move, float dt, Func<string, bool> meets)
        {
            Bumped = new Point(-1, -1);
            if (move.LengthSquared() > 1f) move.Normalize();
            Moving = move.LengthSquared() > 0.04f;
            if (!Moving) return;
            Facing = move;
            var delta = move * Speed * dt;
            var before = Position;
            MoveAxis(field, new Vector2(delta.X, 0f), meets);
            MoveAxis(field, new Vector2(0f, delta.Y), meets);
            // Corner help: pushing straight into a wall while half past a corner slides round it.
            if (Position == before)
            {
                var side = new Vector2(-move.Y, move.X);
                foreach (float s in new[] { 1f, -1f })
                {
                    var tryPos = Position + side * s * Speed * dt;
                    if (Fits(field, tryPos, meets) && Fits(field, tryPos + move * (HalfSize + 2f), meets)) { Position = tryPos; break; }
                }
            }
            Walked += Vector2.Distance(before, Position);
        }

        private void MoveAxis(WorldMapField field, Vector2 delta, Func<string, bool> meets)
        {
            if (delta == Vector2.Zero) return;
            var next = Position + delta;
            if (Fits(field, next, meets)) { Position = next; return; }
            // Slide up to the wall.
            float step = Math.Sign(delta.X + delta.Y) * 0.5f;
            var axis = delta.X != 0f ? new Vector2(1, 0) : new Vector2(0, 1);
            for (int i = 0; i < 64 && Fits(field, Position + axis * step, meets); i++) Position += axis * step;
            var probe = Position + axis * Math.Sign(delta.X + delta.Y) * (HalfSize + 1f);
            Bumped = field.CellOf(probe);
        }

        public readonly bool Fits(WorldMapField field, Vector2 p, Func<string, bool> meets)
        {
            float h = HalfSize;
            int x0 = (int)MathF.Floor((p.X - h) / field.CellSize), x1 = (int)MathF.Floor((p.X + h - 0.01f) / field.CellSize);
            int y0 = (int)MathF.Floor((p.Y - h) / field.CellSize), y1 = (int)MathF.Floor((p.Y + h - 0.01f) / field.CellSize);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (!field.IsWalkable(x, y, meets)) return false;
            return true;
        }
    }
}
