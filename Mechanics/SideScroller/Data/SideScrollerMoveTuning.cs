namespace ECS_Base.Mechanics.SideScroller.Data
{
    /// <summary>
    /// Numbers of the optional extra moves (<see cref="Systems.SideScrollerMoves"/>): air dive, belly slide, slide hop,
    /// ground pound and pound jump, plus the pop a game gives when it refreshes a dive (catching a thrown partner,
    /// stomping). Pixels, seconds, pixels per second. <see cref="Default"/> is tuned for the 16 px hero of
    /// <see cref="SideScrollerTuning.Default"/> (run 150, jump 350, gravity 1100).
    /// </summary>
    public struct SideScrollerMoveTuning
    {
        // Air dive: a forward lunge out of a jump, once per air time.
        public bool Dive;
        /// <summary>Horizontal speed at the start of a dive (kept if already faster).</summary>
        public float DiveSpeedX;
        /// <summary>Vertical speed set at the start of a dive (negative = a small hop up, so a dive at the apex still travels).</summary>
        public float DiveSpeedY;
        /// <summary>Gravity multiplier during the dive (floatier than a fall).</summary>
        public float DiveGravityScale;
        /// <summary>Horizontal slowdown during the dive, px/s^2.</summary>
        public float DiveDrag;
        /// <summary>Acceleration while holding against the dive (brake), px/s^2.</summary>
        public float DiveBrake;
        public float DiveMaxFall;

        // Belly slide: a dive that lands keeps sliding; the dive button on the ground starts one too.
        public bool Slide;
        public float GroundSlideSpeed;
        public float SlideFriction;
        /// <summary>The slide ends below this speed.</summary>
        public float SlideMinSpeed;
        /// <summary>Jump out of a slide: vertical speed, horizontal speed multiplier and cap.</summary>
        public float SlideHopSpeedY;
        public float SlideHopBoost;
        public float SlideHopMaxX;
        /// <summary>A jump pressed this long before a dive lands becomes a slide hop on the landing frame.</summary>
        public float HopBuffer;

        // Ground pound: down in the air: a short hang, a fast drop, then a high jump if jump comes quickly.
        public bool Pound;
        public float PoundHangTime;
        public float PoundSpeed;
        /// <summary>Minimum seconds in the air before a pound can start (no pound from a tiny hop off the ground).</summary>
        public float PoundMinAirTime;
        /// <summary>Seconds stuck after a pound landing (unless jump starts a pound jump).</summary>
        public float PoundRecover;
        public float PoundJumpWindow;
        public float PoundJumpSpeed;

        /// <summary>Upward speed of <see cref="Systems.SideScrollerMoves.RefreshDive"/> pops (partner catch).</summary>
        public float RefreshPopSpeed;

        public static SideScrollerMoveTuning Default => new SideScrollerMoveTuning
        {
            Dive = true,
            DiveSpeedX = 265f,
            DiveSpeedY = -150f,
            DiveGravityScale = 0.8f,
            DiveDrag = 70f,
            DiveBrake = 700f,
            DiveMaxFall = 300f,

            Slide = true,
            GroundSlideSpeed = 230f,
            SlideFriction = 330f,
            SlideMinSpeed = 45f,
            SlideHopSpeedY = 300f,
            SlideHopBoost = 1.12f,
            SlideHopMaxX = 300f,
            HopBuffer = 0.12f,

            Pound = true,
            PoundHangTime = 0.12f,
            PoundSpeed = 470f,
            PoundMinAirTime = 0.06f,
            PoundRecover = 0.14f,
            PoundJumpWindow = 0.2f,
            PoundJumpSpeed = 445f,

            RefreshPopSpeed = 250f,
        };

        /// <summary>Peak height in pixels of a pound jump (ignoring apex hang), for level design checks.</summary>
        public readonly float PoundJumpHeight(float gravity) => gravity > 0f ? PoundJumpSpeed * PoundJumpSpeed / (2f * gravity) : 0f;
    }
}
