using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>
    /// Wind up, then lunge in a straight line at the target. Between leaps the entity's normal
    /// movement (e.g. ChaseTarget) drives it, optionally sped up when close with a clear shot.
    /// </summary>
    public struct LeapAttackComponent
    {
        // Tuning
        public float TriggerRange;
        public float MinRange;
        public float WindupDuration;
        public float LeapDuration;
        public float LeapSpeed;
        public float Interval;
        public float CloseBoostRange;
        public float CloseBoostMultiplier;

        // State
        public float Cooldown;
        public float WindupRemaining;
        public float LeapRemaining;
        public Vector2 Direction;

        public bool IsWindingUp => WindupRemaining > 0f;
        public bool IsLeaping => LeapRemaining > 0f;
        /// <summary>0 at the start of the wind-up, 1 when the leap fires. Presentation reads this for a tell.</summary>
        public float WindupProgress => WindupDuration > 0f ? 1f - MathHelper.Clamp(WindupRemaining / WindupDuration, 0f, 1f) : 1f;

        public LeapAttackComponent(float triggerRange, float windupDuration, float leapDuration, float leapSpeed, float interval,
            float initialCooldown, float minRange = 38f, float closeBoostRange = 0f, float closeBoostMultiplier = 1f)
        {
            TriggerRange = triggerRange; MinRange = minRange; WindupDuration = windupDuration; LeapDuration = leapDuration;
            LeapSpeed = leapSpeed; Interval = interval; CloseBoostRange = closeBoostRange; CloseBoostMultiplier = closeBoostMultiplier;
            Cooldown = initialCooldown; WindupRemaining = 0f; LeapRemaining = 0f; Direction = Vector2.UnitX;
        }
    }
}
