using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.WorldMap.Data
{
    /// <summary>The traveller on a <see cref="WorldMapGraph"/>: stands on <see cref="Node"/> or walks toward <see cref="Target"/>.</summary>
    public struct WorldMapCursor
    {
        public int Node;
        public int Target;
        public float Progress;
        /// <summary>Pixels per second along a path.</summary>
        public float Speed;
        public Vector2 Position;

        public WorldMapCursor(WorldMapGraph graph, int node, float speed = 220f)
        {
            Node = node;
            Target = -1;
            Progress = 0f;
            Speed = speed;
            Position = graph.Nodes[node].Position;
        }

        public readonly bool Moving => Target >= 0;

        /// <summary>Starts walking toward the open neighbour in <paramref name="direction"/>. False if there is none or already moving.</summary>
        public bool TryMove(WorldMapGraph graph, Vector2 direction, Func<string, bool> isCleared)
        {
            if (Moving) return false;
            int next = graph.NeighbourToward(Node, direction, isCleared);
            if (next < 0) return false;
            Target = next;
            Progress = 0f;
            return true;
        }

        /// <summary>Advances along the path. Returns true on the frame it arrives.</summary>
        public bool Step(WorldMapGraph graph, float dt)
        {
            if (!Moving) { Position = graph.Nodes[Node].Position; return false; }
            var a = graph.Nodes[Node].Position;
            var b = graph.Nodes[Target].Position;
            float length = Math.Max(1f, Vector2.Distance(a, b));
            Progress = Math.Min(1f, Progress + Speed * dt / length);
            Position = Vector2.Lerp(a, b, Progress);
            if (Progress < 1f) return false;
            Node = Target;
            Target = -1;
            Progress = 0f;
            Position = b;
            return true;
        }
    }
}
