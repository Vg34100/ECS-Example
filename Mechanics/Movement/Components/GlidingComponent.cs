namespace ECS_Base.Mechanics.Movement.Components
{
    public struct GlidingComponent
    {
        public bool IsGliding;
        public float MaxFallSpeed;
        public float AirSteerForce;
        public float GlideGravityScale;
        /// <summary>Input, written by the game's input layer each frame (the system reads no devices): glide button held.</summary>
        public bool GlideHeld;
        /// <summary>Input: horizontal steer -1..1.</summary>
        public float SteerX;

        public GlidingComponent(float maxFallSpeed = 70f, float airSteerForce = 450f, float glideGravityScale = 0.25f)
        {
            IsGliding = false;
            MaxFallSpeed = maxFallSpeed;
            AirSteerForce = airSteerForce;
            GlideGravityScale = glideGravityScale;
            GlideHeld = false;
            SteerX = 0f;
        }
    }
}
