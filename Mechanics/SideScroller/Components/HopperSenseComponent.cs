namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>
    /// Gives a <see cref="HopperComponent"/> eyes (run <see cref="Systems.HopperSenseSystem"/> before
    /// <see cref="Systems.SideScrollerAiSystem"/>): before each hop it looks one hop ahead and turns (or waits) instead of
    /// hopping into a wall, off a deep drop, or into water / a hazard; it hops toward the target only when the target is
    /// in <see cref="Range"/> and that way is clear; a wall bumped in the air turns it on landing; idle hoppers wander with
    /// pauses. Turns are rate limited by <see cref="TurnCooldown"/> (no flip-flopping in a corner).
    /// The sense owns targeting: it zeroes the hopper's own <see cref="HopperComponent.Range"/>.
    /// </summary>
    public struct HopperSenseComponent
    {
        /// <summary>How far one hop carries the body (px past its leading edge).</summary>
        public float Reach;
        /// <summary>A wall at least this tall (px above the feet) cannot be hopped onto.</summary>
        public int ClearHeight;
        /// <summary>A landing spot more than this many px below the feet is a drop to avoid.</summary>
        public int MaxDrop;
        /// <summary>Chase the target within this distance (px).</summary>
        public float Range;
        /// <summary>The target must be within this many px above or below to be chased.</summary>
        public float RangeHeight;
        /// <summary>Seconds after a turn before it may turn again.</summary>
        public float TurnCooldown;
        /// <summary>Idle wander: random pause before the next hop (seconds).</summary>
        public float PauseMin, PauseMax;
        /// <summary>Idle wander: chance (0..1) to turn around before a hop when the way is clear.</summary>
        public float WanderTurnChance;
        public bool AvoidWater;

        // State.
        public float Cooldown;
        public bool BumpedInAir;
        public bool Chasing;
        public uint Seed;
        public bool Initialized;

        public HopperSenseComponent(float reach, int clearHeight, int maxDrop, float range, uint seed = 1u)
        {
            this = default;
            Reach = reach;
            ClearHeight = clearHeight;
            MaxDrop = maxDrop;
            Range = range;
            RangeHeight = 48f;
            TurnCooldown = 0.9f;
            PauseMin = 0.8f;
            PauseMax = 2.4f;
            WanderTurnChance = 0.2f;
            AvoidWater = true;
            Seed = seed == 0 ? 1u : seed;
        }
    }
}
