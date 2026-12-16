namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Dig run camera numbers (DigCameraSystem.Step). The camera follows a target (the miner plus a look-ahead toward
    /// the aim) with a framerate-independent exponential ease: each second it closes 1 - e^-rate of the remaining gap.
    /// Only the position is smoothed; the zoom rests on whole steps and the final view is rounded to whole screen
    /// pixels so point-sampled art never shimmers.
    /// </summary>
    public static class DigCameraTuning
    {
        /// <summary>Position follow rate (1/s). 5 = about 63% of the gap closed in 0.2 s, 99% in about 0.9 s.</summary>
        public const float FollowRate = 5f;

        /// <summary>Look-ahead distance toward the aim (mouse cursor or right stick), in map pixels.</summary>
        public const float LookAhead = 12f;

        /// <summary>Rate (1/s) at which the look-ahead offset swings to a new aim: slower than the follow, so flicking
        /// the cursor across the miner glides instead of jumping.</summary>
        public const float LookAheadRate = 3.5f;

        /// <summary>Zoom ease between whole steps (1/s, in log space).</summary>
        public const float ZoomRate = 9f;

        /// <summary>While the zoom eases, the follow runs this much faster so the miner stays centred (no swimming).</summary>
        public const float ZoomFollowBoost = 4f;

        /// <summary>A target jump bigger than this (map pixels, one frame) is a teleport or swap: the camera snaps.</summary>
        public const float SnapDistance = 96f;
    }
}
