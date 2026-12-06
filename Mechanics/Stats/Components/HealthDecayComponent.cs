namespace ECS_Base.Mechanics.Stats.Components
{
    /// <summary>
    /// Loses <see cref="PerSecond"/> health every second (ignores invulnerability and damage modifiers: it is a clock,
    /// not damage) until it dies. Run by HealthDecaySystem. E.g. a temporary summon that wears out.
    /// </summary>
    public struct HealthDecayComponent
    {
        public float PerSecond;
        public HealthDecayComponent(float perSecond) { PerSecond = perSecond; }

        /// <summary>A decay that empties a full <paramref name="maxHealth"/> in <paramref name="seconds"/>.</summary>
        public static HealthDecayComponent Over(float maxHealth, float seconds) =>
            new HealthDecayComponent(seconds > 0f ? maxHealth / seconds : 0f);
    }
}
