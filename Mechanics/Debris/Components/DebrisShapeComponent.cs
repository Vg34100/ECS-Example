using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Debris.Components
{
    /// <summary>
    /// A short-lived solid outline left in the world (a wreck, rubble): a closed polygon (or an open polyline) in world
    /// space. It stops the shots the prototype says it stops on any of its edges, can be routed around (a
    /// <see cref="Navigation.Components.NavigationObstacleComponent"/> box), and disappears after <see cref="Lifetime"/> or
    /// after <see cref="HitsLeft"/> blocked shots. A closed shape only stops shots coming in: a shot that starts inside
    /// it (fired by something standing in it) flies out freely. It never moves.
    /// </summary>
    public struct DebrisShapeComponent
    {
        /// <summary>The corners, world space. Treat as read-only (the array is shared by copies of the struct).</summary>
        public Vector2[] Points;
        /// <summary>True: the last point joins the first (a polygon). False: an open polyline.</summary>
        public bool Closed;
        public Vector2 Center;
        /// <summary>Farthest corner from <see cref="Center"/> (broad-phase reject).</summary>
        public float Radius;
        /// <summary>Half the solid thickness of the edges.</summary>
        public float HalfThickness;
        public float Age;
        public float Lifetime;
        /// <summary>Shots it can still stop before breaking (ignored when <see cref="Unbreakable"/>).</summary>
        public int HitsLeft;
        /// <summary>Shots it could stop when new (for wear readouts).</summary>
        public int HitsMax;
        public bool Unbreakable;

        /// <param name="hits">Shots it stops before breaking; 0 or less = unbreakable.</param>
        public DebrisShapeComponent(Vector2[] points, bool closed, float halfThickness, float lifetime, int hits)
        {
            Points = points ?? Array.Empty<Vector2>();
            Closed = closed && Points.Length >= 3;
            Center = Vector2.Zero;
            foreach (var p in Points) Center += p;
            if (Points.Length > 0) Center /= Points.Length;
            Radius = 0f;
            foreach (var p in Points) Radius = MathF.Max(Radius, Vector2.Distance(p, Center));
            HalfThickness = halfThickness;
            Age = 0f;
            Lifetime = lifetime;
            HitsLeft = hits;
            HitsMax = hits;
            Unbreakable = hits <= 0;
        }

        public readonly float Remaining => Lifetime - Age;
        public readonly int EdgeCount => Points == null || Points.Length < 2 ? 0 : Closed ? Points.Length : Points.Length - 1;
        public readonly (Vector2 A, Vector2 B) Edge(int index) => (Points[index], Points[(index + 1) % Points.Length]);

        /// <summary>Inside a closed shape (even-odd rule, so concave shapes work). Always false for an open polyline.</summary>
        public readonly bool Contains(Vector2 point)
        {
            if (!Closed) return false;
            bool inside = false;
            for (int i = 0, j = Points.Length - 1; i < Points.Length; j = i++)
            {
                Vector2 a = Points[i], b = Points[j];
                if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }
    }
}
