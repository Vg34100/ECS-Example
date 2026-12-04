using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// Status effect: while Remaining &gt; 0 the entity's movement input is reversed.
    /// Read by movement code through <see cref="MovementConfusion.Apply"/>; ConfusionZoneSystem counts it down.
    /// </summary>
    public struct MovementConfusionComponent
    {
        public float Remaining;
        public MovementConfusionComponent(float remaining) { Remaining = remaining; }
        public bool IsActive => Remaining > 0f;
    }

    /// <summary>
    /// A circular area that confuses movers (entities with TopDownMovementComponent) standing in it once armed.
    /// The position is the circle's center.
    /// </summary>
    public struct ConfusionZoneComponent
    {
        public float Radius;
        /// <summary>Telegraph time before the zone starts confusing.</summary>
        public float ArmDelay;
        public float ArmDuration;
        /// <summary>Seconds the zone stays active once armed.</summary>
        public float Lifetime;
        /// <summary>How long confusion lasts after leaving the zone.</summary>
        public float Linger;
        public bool IsArmed => ArmDelay <= 0f;
        /// <summary>0..1 while arming, for the telegraph.</summary>
        public float ArmProgress => ArmDuration > 0f ? 1f - MathHelper.Clamp(ArmDelay / ArmDuration, 0f, 1f) : 1f;

        public ConfusionZoneComponent(float radius, float armDelay, float lifetime, float linger)
        { Radius = radius; ArmDelay = armDelay; ArmDuration = armDelay; Lifetime = lifetime; Linger = linger; }
    }

    public static class MovementConfusion
    {
        /// <summary>Returns <paramref name="input"/> reversed while the entity is confused.</summary>
        public static Vector2 Apply(Core.World world, Core.Entity entity, Vector2 input) =>
            world.TryGetComponent<MovementConfusionComponent>(entity, out var confusion) && confusion.IsActive ? -input : input;
    }
}
