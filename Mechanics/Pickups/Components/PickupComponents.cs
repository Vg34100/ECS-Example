namespace ECS_Base.Mechanics.Pickups.Components
{
    /// <summary>
    /// A pickup lying in the world that despawns after <see cref="Lifetime"/> seconds (the last <see cref="WarnSeconds"/>
    /// are its warning: the game blinks it), drifts to a collector within <see cref="MagnetRadius"/> and is collected
    /// within <see cref="CollectRadius"/>. Its PositionComponent is its centre. Stepped by
    /// <see cref="Systems.TimedPickupSystem"/>. Generic: what it gives is another component (e.g. <see cref="HealPickupComponent"/>).
    /// </summary>
    public struct TimedPickupComponent
    {
        public float Lifetime;
        public float Age;
        public float WarnSeconds;
        public float MagnetRadius;
        public float MagnetSpeed;
        public float CollectRadius;

        public TimedPickupComponent(float lifetime, float warnSeconds, float magnetRadius, float magnetSpeed, float collectRadius)
        {
            Lifetime = lifetime; Age = 0f; WarnSeconds = warnSeconds;
            MagnetRadius = magnetRadius; MagnetSpeed = magnetSpeed; CollectRadius = collectRadius;
        }

        /// <summary>Seconds before it despawns.</summary>
        public float Left => Lifetime - Age;
        /// <summary>In its last <see cref="WarnSeconds"/>.</summary>
        public bool Warning => Lifetime > 0f && Left <= WarnSeconds;
    }

    /// <summary>
    /// Heals the collector: <see cref="Amount"/> health, or <see cref="MaxHealthShare"/> of its max health when that is more
    /// (big pools heal a share), never above max. With <see cref="OnlyWhenHurt"/> a collector at full health leaves it
    /// where it is (no magnet, no pickup) so it is not wasted.
    /// </summary>
    public struct HealPickupComponent
    {
        public float Amount;
        public float MaxHealthShare;
        public bool OnlyWhenHurt;

        public HealPickupComponent(float amount, float maxHealthShare = 0f, bool onlyWhenHurt = true)
        {
            Amount = amount; MaxHealthShare = maxHealthShare; OnlyWhenHurt = onlyWhenHurt;
        }
    }

    /// <summary>Marks an entity that collects <see cref="TimedPickupComponent"/>s (usually the player).</summary>
    public struct PickupCollectorComponent { }
}
