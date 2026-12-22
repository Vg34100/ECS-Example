using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>
    /// A shield on one side: hits arriving from within <see cref="HalfArc"/> radians of <see cref="Facing"/> are
    /// blocked (see <see cref="FrontGuard.Blocks"/>). Who sets <see cref="Facing"/> is up to the prototype (usually the
    /// movement or target direction, <see cref="Systems.FrontGuardSystem"/>).
    /// </summary>
    public struct FrontGuardComponent
    {
        public Vector2 Facing;
        public float HalfArc;
        /// <summary>Turn rate toward the target in radians per second (0 = never turns by itself).</summary>
        public float TurnRate;

        public FrontGuardComponent(float halfArc, float turnRate)
        {
            Facing = Vector2.UnitY;
            HalfArc = halfArc;
            TurnRate = turnRate;
        }
    }

    public static class FrontGuard
    {
        /// <summary>
        /// Is a hit travelling along <paramref name="hitDirection"/> (from the attacker toward the guard) blocked?
        /// The hit comes from the front when it travels against the facing.
        /// </summary>
        public static bool Blocks(FrontGuardComponent guard, Vector2 hitDirection)
        {
            if (hitDirection.LengthSquared() < 1e-6f || guard.Facing.LengthSquared() < 1e-6f) return false;
            Vector2 incoming = -Vector2.Normalize(hitDirection);
            float dot = Vector2.Dot(incoming, Vector2.Normalize(guard.Facing));
            return dot >= System.MathF.Cos(guard.HalfArc);
        }
    }
}
