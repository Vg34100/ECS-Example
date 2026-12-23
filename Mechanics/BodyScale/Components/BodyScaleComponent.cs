namespace ECS_Base.Mechanics.BodyScale.Components
{
    /// <summary>A body that can be small or its normal size (see <see cref="Data.ScaleRules"/>).</summary>
    public struct BodyScaleComponent
    {
        public bool Small;
        /// <summary>Seconds until the size can change again.</summary>
        public float Cooldown;
        /// <summary>Seconds since the last change (for presentation).</summary>
        public float SinceChange;
    }
}
