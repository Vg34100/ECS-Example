using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Telegraph for timed attacks: the attacker visibly winds up for <see cref="Duration"/> seconds
    /// before it fires. The wind-up uses the last part of the attack's cooldown, so fire rate is unchanged.
    /// Presentation reads <see cref="IsWindingUp"/>, <see cref="Progress"/> and <see cref="AimDirection"/>.
    /// </summary>
    public struct AttackWindupComponent
    {
        public float Duration;
        public float Remaining;
        public Vector2 AimDirection;

        public bool IsWindingUp => Remaining > 0f;
        /// <summary>0 when the wind-up starts, 1 at the moment of firing.</summary>
        public float Progress => Duration > 0f ? 1f - MathHelper.Clamp(Remaining / Duration, 0f, 1f) : 1f;

        public AttackWindupComponent(float duration)
        {
            Duration = duration; Remaining = 0f; AimDirection = Vector2.UnitX;
        }
    }
}
