namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Arms when the entity's target comes within <see cref="TriggerRange"/>, holds still while the
    /// fuse burns, then bursts into a ring of projectiles and dies.
    /// </summary>
    public struct ProximityFuseComponent
    {
        // Tuning
        public float TriggerRange;
        public float FuseDuration;
        public bool RequiresLineOfSight;
        public int BurstCount;
        public float BurstDamage;
        public float BurstSpeed;
        public float BurstLifetime;

        // State
        public bool Armed;
        public float Remaining;

        /// <summary>0 when the fuse is lit, 1 at detonation. Presentation reads this for a tell.</summary>
        public float Progress => Armed && FuseDuration > 0f ? 1f - System.Math.Clamp(Remaining / FuseDuration, 0f, 1f) : 0f;

        public ProximityFuseComponent(float triggerRange, float fuseDuration, int burstCount, float burstDamage, float burstSpeed,
            float burstLifetime = 0f, bool requiresLineOfSight = true)
        {
            TriggerRange = triggerRange; FuseDuration = fuseDuration; RequiresLineOfSight = requiresLineOfSight;
            BurstCount = burstCount; BurstDamage = burstDamage; BurstSpeed = burstSpeed; BurstLifetime = burstLifetime;
            Armed = false; Remaining = fuseDuration;
        }
    }
}
