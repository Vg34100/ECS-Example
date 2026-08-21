namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Generic temporary combat multiplier for prototype-specific weapon systems to consume.</summary>
    public struct TimedCombatModifierComponent
    {
        public float Remaining;
        public float FireRateMultiplier;
        public TimedCombatModifierComponent(float remaining, float fireRateMultiplier = 1f)
        { Remaining = remaining; FireRateMultiplier = fireRateMultiplier; }
    }
}
