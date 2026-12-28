namespace ECS_Base.Mechanics.Stats.Components
{
    /// <summary>
    /// Heals <see cref="FractionPerSecond"/> of max health a second once <see cref="Delay"/> seconds have passed without
    /// a health drop (any damage restarts the wait). <see cref="HealthRegenSystem"/> runs it.
    /// </summary>
    public struct HealthRegenComponent
    {
        public float FractionPerSecond;
        public float Delay;
        public float Waited;
        public float LastHealth;
        public HealthRegenComponent(float fractionPerSecond, float delay)
        { FractionPerSecond = fractionPerSecond; Delay = delay; Waited = 0f; LastHealth = -1f; }
    }
}
