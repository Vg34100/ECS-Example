namespace ECS_Base.Mechanics.SideScroller.Data
{
    /// <summary>
    /// Every number of the side-view controller in one place (pixels, seconds, pixels per second). Games keep a copy per
    /// body (as a component) and change it for badges, power-ups or enemy kinds. <see cref="Default"/> is a tight,
    /// generous hero tuned for 16 px tiles: ~3.3 tiles full jump, ~1 tile tap jump.
    /// </summary>
    public struct SideScrollerTuning
    {
        // Running
        public float RunSpeed;
        public float GroundAcceleration;
        /// <summary>Acceleration while the stick points against the current motion (snappy turns).</summary>
        public float TurnAcceleration;
        public float GroundDeceleration;
        public float AirAcceleration;
        public float AirDeceleration;

        // Jumping
        public float JumpSpeed;
        public float Gravity;
        /// <summary>Gravity multiplier while falling (heavier fall reads better).</summary>
        public float FallGravityMultiplier;
        public float MaxFallSpeed;
        /// <summary>Releasing jump while rising multiplies the upward speed by this (variable jump height).</summary>
        public float JumpCutMultiplier;
        /// <summary>Near the top of a jump (|vy| below this) with jump held, gravity is scaled by <see cref="ApexGravityMultiplier"/>.</summary>
        public float ApexThreshold;
        public float ApexGravityMultiplier;
        public float CoyoteTime;
        public float JumpBufferTime;
        public int AirJumps;
        public float AirJumpSpeed;
        /// <summary>Holding jump while falling caps the fall at this speed (0 = off; a glide / feather-fall option).</summary>
        public float HeldJumpMaxFall;

        // Walls
        public bool WallSlide;
        public float WallSlideSpeed;
        public bool WallJump;
        public float WallJumpSpeedX;
        public float WallJumpSpeedY;
        /// <summary>After a wall jump, air control is reduced for this long so the kick away actually happens.</summary>
        public float WallJumpControlLock;
        /// <summary>Wall contact needs at least this many solid pixels beside the body's middle rows.</summary>
        public int WallContactPixels;

        /// <summary>One-way tiles are ignored for this long after a down + jump drop-through.</summary>
        public float DropThroughTime;

        /// <summary>
        /// Sideways force zones (wind) shift the target run speed by acceleration x this many seconds, so a gust drifts
        /// a standing body and slows a running one instead of being cancelled by ground friction. 0 = the force is
        /// just added to the velocity (old behavior).
        /// </summary>
        public float ForceToSpeed;

        public static SideScrollerTuning Default => new SideScrollerTuning
        {
            RunSpeed = 150f,
            GroundAcceleration = 1400f,
            TurnAcceleration = 2600f,
            GroundDeceleration = 1800f,
            AirAcceleration = 1100f,
            AirDeceleration = 500f,
            ForceToSpeed = 0.12f,

            JumpSpeed = 350f,
            Gravity = 1100f,
            FallGravityMultiplier = 1.35f,
            MaxFallSpeed = 340f,
            JumpCutMultiplier = 0.45f,
            ApexThreshold = 40f,
            ApexGravityMultiplier = 0.55f,
            CoyoteTime = 0.1f,
            JumpBufferTime = 0.12f,
            AirJumps = 0,
            AirJumpSpeed = 290f,
            HeldJumpMaxFall = 0f,

            WallSlide = true,
            WallSlideSpeed = 70f,
            WallJump = true,
            WallJumpSpeedX = 170f,
            WallJumpSpeedY = 300f,
            WallJumpControlLock = 0.16f,
            WallContactPixels = 4,

            DropThroughTime = 0.25f,
        };

        /// <summary>A ground walker (enemy): no jumps from input, no wall tricks.</summary>
        public static SideScrollerTuning Walker(float speed) => new SideScrollerTuning
        {
            RunSpeed = speed,
            GroundAcceleration = 2000f,
            TurnAcceleration = 4000f,
            GroundDeceleration = 2000f,
            AirAcceleration = 400f,
            AirDeceleration = 100f,
            JumpSpeed = 300f,
            Gravity = 1100f,
            FallGravityMultiplier = 1.2f,
            MaxFallSpeed = 340f,
            JumpCutMultiplier = 1f,
            CoyoteTime = 0f,
            JumpBufferTime = 0f,
            WallSlide = false,
            WallJump = false,
            WallContactPixels = 4,
            DropThroughTime = 0f,
        };

        /// <summary>Peak height in pixels of a full (held) jump from the ground, ignoring apex hang.</summary>
        public readonly float FullJumpHeight => Gravity > 0f ? JumpSpeed * JumpSpeed / (2f * Gravity) : 0f;
    }
}
