using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.WorldMap.Data
{
    /// <summary>A stop on the world map (a level, a shop, a house). <see cref="Requires"/> = node ids that must be cleared first.</summary>
    public sealed class WorldMapNode
    {
        public string Id;
        public Vector2 Position;
        public string[] Requires = Array.Empty<string>();
        public WorldMapNode(string id, Vector2 position, params string[] requires)
        {
            Id = id;
            Position = position;
            Requires = requires ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Nodes joined by paths. A node is open when all its <see cref="WorldMapNode.Requires"/> are cleared; the cursor can
    /// walk a path only into an open node. Direction input picks the path that best matches the stick.
    /// </summary>
    public sealed class WorldMapGraph
    {
        public List<WorldMapNode> Nodes { get; } = new List<WorldMapNode>();
        public List<(int A, int B)> Paths { get; } = new List<(int, int)>();

        public int Add(WorldMapNode node) { Nodes.Add(node); return Nodes.Count - 1; }
        public void Join(int a, int b) => Paths.Add((a, b));
        public int IndexOf(string id) => Nodes.FindIndex(n => n.Id == id);

        public bool IsOpen(int node, Func<string, bool> isCleared)
        {
            if (node < 0 || node >= Nodes.Count) return false;
            foreach (var need in Nodes[node].Requires) if (!isCleared(need)) return false;
            return true;
        }

        public IEnumerable<int> Neighbours(int node)
        {
            foreach (var (a, b) in Paths)
            {
                if (a == node) yield return b;
                else if (b == node) yield return a;
            }
        }

        /// <summary>The open neighbour of <paramref name="from"/> best matching <paramref name="direction"/> (within 60 degrees), or -1.</summary>
        public int NeighbourToward(int from, Vector2 direction, Func<string, bool> isCleared)
        {
            if (direction.LengthSquared() < 0.01f) return -1;
            direction.Normalize();
            int best = -1;
            float bestDot = 0.5f;
            foreach (int n in Neighbours(from))
            {
                var d = Nodes[n].Position - Nodes[from].Position;
                if (d.LengthSquared() < 0.01f) continue;
                d.Normalize();
                float dot = Vector2.Dot(d, direction);
                if (dot > bestDot && IsOpen(n, isCleared)) { bestDot = dot; best = n; }
            }
            return best;
        }
    }
}
