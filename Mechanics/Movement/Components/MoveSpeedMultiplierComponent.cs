namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// Scales the speed TopDownMovementSystem gives this entity (0.5 = half speed). Whoever adds it
    /// owns removing it (e.g. a channel that slows its caster while it runs).
    /// </summary>
    public struct MoveSpeedMultiplierComponent
    {
        public float Multiplier;
        public MoveSpeedMultiplierComponent(float multiplier) { Multiplier = multiplier; }
    }
}
