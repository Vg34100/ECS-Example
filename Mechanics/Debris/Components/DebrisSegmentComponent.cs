using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Debris.Components
{
    /// <summary>
    /// A short-lived solid line segment (wreckage, rubble): it stops the shots the prototype says it stops, can be routed
    /// around (it becomes a <see cref="Navigation.Components.NavigationObstacleComponent"/> once it has settled), and
    /// disappears after <see cref="Lifetime"/> or after <see cref="HitsLeft"/> blocked shots. It may fly a little when
    /// spawned (velocity and spin that die out with <see cref="Drag"/>).
    /// </summary>
    public struct DebrisSegmentComponent
    {
        public Vector2 A;
        public Vector2 B;
        /// <summary>Half the solid thickness of the line.</summary>
        public float HalfThickness;
        public float Age;
        public float Lifetime;
        /// <summary>Shots it can still stop before breaking; 0 or less = unlimited.</summary>
        public int HitsLeft;
        public bool Unbreakable;
        public Vector2 Velocity;
        public float Spin;
        /// <summary>Per second: velocity and spin are multiplied by exp(-Drag * dt).</summary>
        public float Drag;
        /// <summary>True once it stopped moving (navigation sees it from then on).</summary>
        public bool Settled;

        public DebrisSegmentComponent(Vector2 a, Vector2 b, float halfThickness, float lifetime, int hits)
        {
            A = a; B = b; HalfThickness = halfThickness; Age = 0f; Lifetime = lifetime;
            HitsLeft = hits; Unbreakable = hits <= 0;
            Velocity = Vector2.Zero; Spin = 0f; Drag = 0f; Settled = true;
        }

        public readonly Vector2 Midpoint => (A + B) * .5f;
        public readonly float Remaining => Lifetime - Age;
    }
}
