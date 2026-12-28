namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>
    /// Per-pilot trigger bookkeeping for Burst Shot and the shot-counting round upgrades
    /// (Last Shot, Crossfire, Perfect Reload, Aftershock). Added lazily by ArenaShotUpgrades.
    /// </summary>
    public struct ArenaShotStateComponent
    {
        /// <summary>Burst rounds still to fire after the current one, per weapon slot (0 = primary, 1 = secondary).</summary>
        public int PrimaryBurstRemaining;
        public int SecondaryBurstRemaining;
        /// <summary>Weapon discharges this run (each burst round counts).</summary>
        public int ShotCounter;
        /// <summary>Seconds since either weapon last fired.</summary>
        public float TimeSinceShot;
        /// <summary>Set by using the ability with Aftershock; consumed by the next discharge.</summary>
        public bool AftershockReady;
        /// <summary>SURGE: seconds of faster fire left after using the ability.</summary>
        public float SurgeRemaining;

        public ArenaShotStateComponent()
        {
            PrimaryBurstRemaining = 0; SecondaryBurstRemaining = 0; ShotCounter = 0;
            TimeSinceShot = 99f; AftershockReady = false;
        }
    }
}
