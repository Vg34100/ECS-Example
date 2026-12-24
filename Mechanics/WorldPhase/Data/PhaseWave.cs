using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.WorldPhase.Data
{
    /// <summary>
    /// A change that spreads out from a point over time (a region coming back as a light is lit): how far it has reached
    /// a cell, 0 (not yet) to 1 (fully changed), with a soft edge a few cells wide. Distances in cells.
    /// </summary>
    public readonly struct PhaseWave
    {
        public readonly Vector2 Origin;
        public readonly float Speed;
        public readonly float Edge;

        public PhaseWave(Vector2 origin, float speed, float edge = 3f)
        {
            Origin = origin;
            Speed = Math.Max(0.01f, speed);
            Edge = Math.Max(0.01f, edge);
        }

        /// <summary>0..1: how changed the cell is <paramref name="seconds"/> after the wave started.</summary>
        public float Amount(Vector2 cell, float seconds)
        {
            float reach = seconds * Speed;
            float d = Vector2.Distance(cell, Origin);
            return MathHelper.Clamp((reach - d) / Edge, 0f, 1f);
        }

        public float Amount(Point cell, float seconds) => Amount(new Vector2(cell.X, cell.Y), seconds);

        /// <summary>Has the wave's front passed the cell (it counts as changed for rules: walkable, named...)?</summary>
        public bool Reached(Point cell, float seconds) => Amount(cell, seconds) >= 0.5f;

        /// <summary>Seconds until every cell within <paramref name="radius"/> is fully changed.</summary>
        public float SecondsToCover(float radius) => (radius + Edge) / Speed;
    }
}
