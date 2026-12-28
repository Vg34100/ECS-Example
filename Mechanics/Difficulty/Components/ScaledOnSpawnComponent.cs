namespace ECS_Base.Mechanics.Difficulty.Components
{
    /// <summary>
    /// Marks a body that <see cref="Systems.SpawnScalingSystem"/> has already looked at (scaled or not), so its health is
    /// scaled exactly once. <see cref="HealthMultiplier"/> is what was applied (1 = left as it was).
    /// </summary>
    public struct ScaledOnSpawnComponent
    {
        public float HealthMultiplier;
        public ScaledOnSpawnComponent(float healthMultiplier) { HealthMultiplier = healthMultiplier; }
    }
}
