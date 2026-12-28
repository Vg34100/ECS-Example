namespace ECS_Base.Mechanics.Stats.Components
{
    /// <summary>
    /// Refills <see cref="StatsComponent.HitShields"/> up to <see cref="Max"/>, one every <see cref="Interval"/> seconds
    /// (the clock restarts after a block). <see cref="JustBlocked"/> is true for the one update a hit was blocked.
    /// </summary>
    public struct HitShieldRechargeComponent
    {
        public int Max;
        public float Interval;
        public float Timer;
        public int SeenBlocks;
        public bool JustBlocked;
        /// <summary>Protection granted after a block, so the rest of a volley does not land the same frame.</summary>
        public float BlockInvulnerable;

        public HitShieldRechargeComponent(int max, float interval, float blockInvulnerable = .5f)
        { Max = max; Interval = interval; Timer = 0f; SeenBlocks = 0; JustBlocked = false; BlockInvulnerable = blockInvulnerable; }
    }
}
