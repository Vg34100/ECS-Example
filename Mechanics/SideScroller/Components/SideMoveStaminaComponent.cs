namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>
    /// Stamina costs for the move add-ons beyond climbing (which <see cref="SideClimbComponent"/> already charges): glide
    /// time, a dash, time underwater. Needs a <see cref="Stats.Components.StaminaComponent"/> on the body. Run by
    /// <see cref="Systems.SideMoveStaminaGateSystem"/> (before the move step: refuses moves you can't pay for) and
    /// <see cref="Systems.SideMoveStaminaDrainSystem"/> (after it: charges what was done). 0 = free.
    /// </summary>
    public struct SideMoveStaminaComponent
    {
        /// <summary>Stamina per second while gliding (rising air lifting the glider is free when <see cref="FreeInUpdraft"/>).</summary>
        public float GlidePerSecond;
        public bool FreeInUpdraft;
        /// <summary>Stamina one dash costs; a dash press with less than this left is refused.</summary>
        public float DashCost;
        /// <summary>Stamina per second with the head under water.</summary>
        public float UnderwaterPerSecond;
        /// <summary>Stamina per second swimming at the surface.</summary>
        public float SurfacePerSecond;
        /// <summary>No stamina comes back while swimming at all (otherwise the surface recharges like the ground).</summary>
        public bool NoRechargeInWater;
        /// <summary>Recharge delay after any of these costs (seconds).</summary>
        public float RechargeDelay;

        // One-frame results (set by the systems).
        /// <summary>Under water with no stamina left this frame (the game decides: wash up, sink, lose...).</summary>
        public bool OutOfBreath;
        /// <summary>A dash press was refused this frame (not enough stamina).</summary>
        public bool DashRefused;
        /// <summary>A glide was stopped this frame because stamina ran out.</summary>
        public bool GlideRefused;
    }
}
